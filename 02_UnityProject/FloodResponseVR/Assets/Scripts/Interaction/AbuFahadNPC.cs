using System.Collections;
using System.Collections.Generic;
using FloodResponse.AI;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// Task 4. Abu Fahad (Rocketbox Male_Adult_19, keffiyeh) in his shop doorway. Before Task 4 he only grumbles when the
    /// player comes near. In Task 4, walking up to him opens the conversation panel beside him:
    ///  - 3 preset replies (always shown, in a shuffled order): respect + a real reason convinces him; an order / a threat
    ///    or a plea without a reason are mistakes (each counted once);
    ///  - TYPE: the player's own words (English or Arabic) go to the backend (POST /api/npc/abu-fahad). The server keeps
    ///    the conversation, makes him answer in character and decides on its own rules whether he is convinced: the
    ///    player's text can never set that. Without the backend the same rules run here (AbuFahadRules).
    /// At most AbuFahadRules.MaxTurns typed turns; after that only the presets remain. Once convinced he says so and the
    /// task completes.
    /// Task 5 (escort): an old man must not walk through strong water. He waits for the player to take his hand (desktop:
    /// click him; VR: point at him and pull the trigger, see AbuFahadHand), then walks slowly beside the player along the
    /// pavement on his side of the street (EscortRoute, no crossing) to the ambulance at the start point, reaching his hand
    /// to the player's. While holding hands the player's speed is capped and he keeps up (half a step behind). He lets go
    /// only if the player walks into the strong water (one mistake, counted once), or, as a safety, if the player gets
    /// more than 8 m from him (no mistake); a notice under the top bar says how to take his hand again. At the ambulance he sits on the rear step and stays
    /// there with the crew for the rest of the mission.
    /// </summary>
    public class AbuFahadNPC : MonoBehaviour
    {
        public Animator animator;
        public UI.WorldTextPanel speech;
        public UI.ConversationPanel conversation;
        [Tooltip("Before the power is cut he waits here, in his doorway on the side away from the live board; afterwards he steps out to where he was built (in front of the door).")]
        public Transform waitSpot;
        public float talkRadius = 3.2f;
        public float remarkRadius = 6f;

        [Header("Task 4: the escort along the pavement")]
        [Tooltip("His fastest pace while holding the player's hand (m/s): more than the player's capped speed (EscortRoute.handSpeed, 1.1), so he never falls behind. Stage 13 (Reem): 1.2 -> 1.4.")]
        public float walkSpeed = 1.4f;
        [Tooltip("The walk clip's own ground speed (m/s): the animation is played faster or slower to match his real pace, so his feet do not slide.")]
        public float clipWalkSpeed = 1.1f;
        [Tooltip("How far behind the player he walks, along the route (metres).")]
        public float followGap = 0.6f;
        [Tooltip("Safety only: he lets go (no mistake) if the player gets further than this from him, e.g. walking away in VR.")]
        public float letGoDistance = 8.0f;
        [Tooltip("When he or the player is this close to the ambulance's rear step, he walks the last steps alone and sits (Task 4 completes).")]
        public float arriveRadius = 2.0f;

        public enum EscortState { None, WaitingForHand, Walking, Seated }
        public EscortState Escort { get; private set; } = EscortState.None;

        public bool Convinced { get; private set; }
        /// <summary>Old name kept for the old scene: true while he walks with the player.</summary>
        public bool IsFollowing => Escort == EscortState.Walking;
        public bool OnTerrace { get; private set; }
        public bool CanTakeHand => Escort == EscortState.WaitingForHand && MissionManager.Instance != null &&
                                   MissionManager.Instance.State.Phase == MissionPhase.EscortOwner;

        static readonly string[] WalkLines =
        {
            "Lead on, my son - these old legs still know this street.",
            "Forty years... and now I walk away from it.",
            "Keep me away from that fast water, my son.",
        };
        float _walkTalkTimer, _waitTalkTimer, _along, _side = 1f, _animPace = 1f;
        bool _offRouteRecorded, _finishing;
        Collider _body;

        static readonly string[] EarlyLines =
        {
            "I'm not leaving my shop!",
            "Go and help the others. I'm fine here.",
            "Forty years this shop has stood. A little water won't move me.",
        };

        AIClient _client;
        AIConfig _config;
        string _sessionId, _conversationId, _lastHis;
        int _trust, _turns, _attempt;
        int[] _order = { 0, 1, 2 };
        bool _waiting, _hostileRecorded, _hintGiven, _endedHint;
        readonly HashSet<int> _presetMistakes = new HashSet<int>();
        float _remarkTimer, _closeTimer;
        Vector3 _spawnPos; Quaternion _spawnRot;

        Vector3 _doorPos; Quaternion _doorRot;
        bool _steppingOut;

        void Awake()
        {
            _doorPos = transform.position; _doorRot = transform.rotation;
            _body = GetComponent<Collider>();
            if (waitSpot != null) transform.SetPositionAndRotation(waitSpot.position, waitSpot.rotation);
            _spawnPos = transform.position; _spawnRot = transform.rotation;
            _config = AIConfig.Load();
            _client = new AIClient(_config);
            _sessionId = System.Guid.NewGuid().ToString("N").Substring(0, 8);
            var mm = MissionManager.Instance;
            if (mm != null)
            {
                mm.MissionRestarted += ResetNpc;
                mm.ObjectiveCompleted += id => { if (id == ObjectiveId.IsolatePower && waitSpot != null) StartCoroutine(StepOut()); };
            }
        }

        /// <summary>The power is off: no more danger from the board, so he comes out of his doorway to the front of the shop.</summary>
        IEnumerator StepOut()
        {
            _steppingOut = true;
            Say("The power is off? Good... but I'm still not leaving my shop.");
            _remarkTimer = 8f;
            yield return new WaitForSeconds(0.8f);
            SetWalking(true);
            while (true)
            {
                Vector3 to = _doorPos - transform.position; to.y = 0f;
                if (to.magnitude < 0.03f) break;
                transform.position = Vector3.MoveTowards(transform.position, new Vector3(_doorPos.x, transform.position.y, _doorPos.z), 0.8f * Time.deltaTime);
                if (to.sqrMagnitude > 0.0004f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6f * Time.deltaTime);
                SnapToGround();
                yield return null;
            }
            SetWalking(false);
            transform.position = _doorPos;
            _steppingOut = false;
        }

        void Start()
        {
            if (conversation != null)
            {
                conversation.OptionChosen += OnOption;
                conversation.TextSent += OnText;
            }
            Say(EarlyLines[0]);
        }

        void ResetNpc()
        {
            StopAllCoroutines();
            Convinced = false; _waiting = false; _trust = 0; _turns = 0; _conversationId = null; _lastHis = null;
            _hostileRecorded = false; _hintGiven = false; _endedHint = false; _presetMistakes.Clear(); _closeTimer = 0f;
            if (Escort == EscortState.Walking) EscortRoute.Instance?.SetHandHeld(false);
            Escort = EscortState.None; _offRouteRecorded = false; _along = 0f; _finishing = false;
            OnTerrace = false; _steppingOut = false; SetWalking(false); SetSitting(false);
            if (_body != null) _body.enabled = true;
            transform.SetPositionAndRotation(_spawnPos, _spawnRot);
            if (conversation != null) { conversation.Close(); conversation.SetBusy(false); conversation.SetTypingAllowed(true); conversation.SetOptionsVisible(true); }
            Say(EarlyLines[0]);
        }

        void Update()
        {
            var mm = MissionManager.Instance;
            Vector3 toPlayer = PlayerReference.FeetPosition - transform.position; toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            FaceSpeechToPlayer();
            if (Escort == EscortState.Seated) return;                              // safe with the ambulance crew
            if (Escort != EscortState.None && mm != null && mm.IsRunning)
            {
                if (_closeTimer > 0f && (_closeTimer -= Time.deltaTime) <= 0f) conversation?.Close();
                UpdateEscort(toPlayer, dist);
                return;
            }
            if (_steppingOut) return;
            if (dist < remarkRadius && toPlayer.sqrMagnitude > 0.01f && !OnTerrace)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), 2.5f * Time.deltaTime);
            if (mm == null || !mm.IsRunning) return;

            if (Convinced)
            {
                if (_closeTimer > 0f && (_closeTimer -= Time.deltaTime) <= 0f) conversation?.Close();
                return;
            }
            if (mm.State.Phase == MissionPhase.ConvinceOwner)
            {
                if (conversation == null) return;
                if (!UI.ConversationPanel.IsOpen && dist <= talkRadius) StartConversation();
                else if (UI.ConversationPanel.IsOpen && dist > talkRadius + 2.5f && !_waiting) conversation.Close();
                return;
            }
            // before his task: a grumble now and then when the player is near
            _remarkTimer -= Time.deltaTime;
            if (dist <= remarkRadius && _remarkTimer <= 0f)
            {
                Say(EarlyLines[Random.Range(0, EarlyLines.Length)]);
                _remarkTimer = 10f;
            }
        }

        // ------------------------------------------------------------------ the conversation
        void StartConversation()
        {
            if (_conversationId == null)
            {
                _attempt++;
                _conversationId = _sessionId + "-" + _attempt + "-" + Random.Range(1000, 9999);
                // shuffle the presets so the good reply is not always in the same place
                _order = new[] { 0, 1, 2 };
                for (int i = 2; i > 0; i--) { int j = Random.Range(0, i + 1); int t = _order[i]; _order[i] = _order[j]; _order[j] = t; }
                _lastHis = AbuFahadRules.Opening;
            }
            Say("");                                                               // his lines are on the panel now
            var options = new string[_order.Length];
            for (int i = 0; i < _order.Length; i++) options[i] = AbuFahadRules.Presets[_order[i]];
            conversation.Open(PanelPosition(), options);
            conversation.SetTypingAllowed(_turns < AbuFahadRules.MaxTurns);
            conversation.ShowHis(_lastHis);
        }

        /// <summary>Beside him, a little towards the player, at reading height; turned to the player.</summary>
        Vector3 PanelPosition()
        {
            Vector3 me = transform.position;
            Vector3 to = PlayerReference.FeetPosition - me; to.y = 0f;
            to = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, to);
            return me + to * 0.8f + side * 1.15f + Vector3.up * 1.5f;
        }

        void OnOption(int button)
        {
            if (Convinced || _waiting || button < 0 || button >= _order.Length) return;
            var mm = MissionManager.Instance;
            int p = _order[button];
            string said = AbuFahadRules.Presets[p], reply = AbuFahadRules.PresetReplies[p];
            conversation.ShowYou(said);
            AITestLogger.Log("[Abu Fahad, preset " + (p + 1) + "] " + said, reply, "preset", 0, Phase(), null);
            if (AbuFahadRules.PresetConvinces[p]) { Convince(AbuFahadRules.PresetDecision[p], reply); return; }
            _lastHis = reply;
            conversation.ShowHis(reply);
            Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position, 0.6f);
            if (mm != null && _presetMistakes.Add(p)) mm.RecordDecision(AbuFahadRules.PresetDecision[p], false);
            mm?.RaiseFeedback(p == 1 ? "SANAD: Orders make him dig in. Show respect and give him a real reason."
                                     : "SANAD: He needs a real reason - the rising water, the flood wave, his life before his goods.", false);
        }

        void OnText(string text)
        {
            if (Convinced || _waiting || _turns >= AbuFahadRules.MaxTurns) return;
            if (text.Length > 200) text = text.Substring(0, 200);
            conversation.ShowYou(text);
            StartCoroutine(TalkRoutine(text));
        }

        IEnumerator TalkRoutine(string text)
        {
            _waiting = true;
            conversation.SetBusy(true);
            conversation.ShowHis(_lastHis, "Abu Fahad is thinking...");
            var mm = MissionManager.Instance;

            NpcResponse r = null; string error = null;
            if (_config.offlineMode) error = "offline mode";
            else
            {
                var req = new NpcRequest { sessionId = _sessionId, conversationId = _conversationId, message = text, context = Context(mm) };
                yield return _client.AskNpc(req, (resp, e) => { r = resp; error = e; });
            }
            if (r == null)
            {
                // no backend: the same rules here
                var s = AbuFahadRules.Read(text);
                int trust = AbuFahadRules.NextTrust(_trust, s);
                int turn = _turns + 1;
                bool ended = turn >= AbuFahadRules.MaxTurns;
                r = new NpcResponse
                {
                    reply = AbuFahadRules.Reply(s, trust, ended), convinced = trust >= AbuFahadRules.MaxTrust, hostile = s.hostile,
                    injection = s.injection, offTopic = s.offTopic, trust = trust, turn = turn, turnsLeft = AbuFahadRules.MaxTurns - turn,
                    ended = ended, source = "local_fallback", model = "rules-v1", latencyMs = -1, ok = true,
                };
                Debug.LogWarning("[Abu Fahad] backend unavailable (" + error + "), using the local rules.");
            }
            _trust = Mathf.Clamp(r.trust, 0, AbuFahadRules.MaxTrust);
            _turns = Mathf.Max(_turns + 1, r.turn);
            mm?.RegisterAiInteraction(r.source != "llm");
            AITestLogger.Log("[Abu Fahad] " + text, r.reply, r.source, r.latencyMs, Phase(), error);
            _waiting = false;
            conversation.SetBusy(false);

            if (r.hostile && !_hostileRecorded && mm != null) { mm.RecordDecision("Abu Fahad: gave him an order / threatened him", false); _hostileRecorded = true; }
            if (r.convinced) { Convince("Abu Fahad: convinced in your own words", r.reply); yield break; }

            _lastHis = r.reply;
            conversation.ShowHis(r.reply, !r.ended && r.turnsLeft > 0 && r.turnsLeft <= 3 ? "(" + r.turnsLeft + " more tries to talk him round)" : "");
            if (r.ended || _turns >= AbuFahadRules.MaxTurns)
            {
                conversation.SetTypingAllowed(false);
                if (!_endedHint) { mm?.RaiseFeedback("SANAD: He has had enough talking. Choose one of the replies on the panel.", false); _endedHint = true; }
            }
            else if (_turns >= 4 && _trust == 0 && !_hintGiven)
            {
                mm?.RaiseFeedback("SANAD: Show him respect and give him a real reason: the rising water, the flood wave, his life before his goods.", false);
                _hintGiven = true;
            }
        }

        void Convince(string decision, string reply)
        {
            var mm = MissionManager.Instance;
            Convinced = true;
            _lastHis = reply;
            conversation.ShowHis(reply);
            conversation.SetOptionsVisible(false);
            Say("Alright... lead the way. Take my hand.");
            Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position);
            _closeTimer = 6f;
            if (mm != null && mm.State.Phase == MissionPhase.ConvinceOwner)
            {
                mm.RecordDecision(decision, true);
                mm.CompleteObjective(ObjectiveId.ConvinceOwner);
            }
            // Task 5: he waits for the player to take his hand
            Escort = EscortState.WaitingForHand; _waitTalkTimer = 10f; _offRouteRecorded = false;
        }

        // ------------------------------------------------------------------ Task 5: the escort
        void UpdateEscort(Vector3 toPlayer, float dist)
        {
            var mm = MissionManager.Instance;
            if (Escort == EscortState.WaitingForHand)
            {
                SetWalking(false);
                if (toPlayer.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), 2.5f * Time.deltaTime);
                if (mm != null && mm.State.Phase == MissionPhase.EscortOwner && (_waitTalkTimer -= Time.deltaTime) <= 0f)
                {
                    Say(dist < 6f ? "Take my hand, my son. Slowly, along the pavement." : "My son! Don't leave me here.");
                    _waitTalkTimer = 10f; _sayClear = 5f;
                }
                if (_sayClear > 0f && (_sayClear -= Time.deltaTime) <= 0f) Say("");
                SnapToGround();
                return;
            }
            var route = EscortRoute.Instance;
            if (Escort != EscortState.Walking || route == null) return;

            Vector3 feet = PlayerReference.FeetPosition;
            float sPlayer = route.Project(feet, out _);

            // Stage 10f: near the ambulance (he or the player within arriveRadius of the rear step) he lets go and walks
            // the last steps by himself, then sits - the player cannot walk past the step, so he never reached the end
            if (!_finishing && route.seat != null)
            {
                Vector3 sp = route.seat.position;
                float dAbu = new Vector2(transform.position.x - sp.x, transform.position.z - sp.z).magnitude;
                float dPl = new Vector2(feet.x - sp.x, feet.z - sp.z).magnitude;
                if (dAbu <= arriveRadius || dPl <= arriveRadius)
                {
                    _finishing = true;
                    route.SetHandHeld(false);
                    if (ObjectiveGuide.Override == route.seat) ObjectiveGuide.Override = null;
                }
            }
            if (!_finishing && dist > letGoDistance) { LetGo(false); return; }

            // he walks on the route line beside the player, half a step behind, never back the way he came. Stage 10e: he
            // is faster than the player's capped speed, so he keeps up; slower near the player (no jerky stop and go)
            float target = _finishing ? route.Length : Mathf.Min(route.Length, sPlayer - followGap);
            float behind = target - _along;
            bool moving = behind > 0.02f;
            float pace = _finishing ? 0.7f : Mathf.Lerp(0.5f, walkSpeed, Mathf.Clamp01(behind / 1.5f));
            float was = _along;
            if (moving) _along = Mathf.MoveTowards(_along, target, pace * Time.deltaTime);
            // Stage 13: the walk animation runs at his real pace (no sliding feet when he walks faster or slower than the clip)
            if (animator != null)
            {
                float real = Time.deltaTime > 0f ? (_along - was) / Time.deltaTime : 0f;
                _animPace = Mathf.MoveTowards(_animPace, moving ? Mathf.Clamp(real / Mathf.Max(0.1f, clipWalkSpeed), 0.6f, 1.4f) : 1f, 2f * Time.deltaTime);
                animator.speed = _animPace;
            }
            Vector3 p = route.PointAt(_along, out Vector3 dir);
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.y = 0f; dir.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float want = Vector3.Dot(feet - p, side) >= 0f ? -1f : 1f;               // on the other side of the line from the player
            _side = Mathf.MoveTowards(_side, want, 1.5f * Time.deltaTime);
            p += side * (_side * 0.3f);
            transform.position = new Vector3(p.x, transform.position.y, p.z);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moving ? dir : new Vector3(toPlayer.x, 0f, toPlayer.z).normalized + dir * 0.01f), 5f * Time.deltaTime);
            SetWalking(moving);
            SnapToGround();

            _walkTalkTimer -= Time.deltaTime;
            if (_walkTalkTimer <= 0f) { Say(WalkLines[Random.Range(0, WalkLines.Length)]); _walkTalkTimer = 15f; _sayClear = 4f; }
            if (_sayClear > 0f && (_sayClear -= Time.deltaTime) <= 0f) Say("");

            if (_along >= route.Length - (_finishing ? 0.03f : 0.25f)) SitAtAmbulance(route);
        }
        float _sayClear;

        /// <summary>The player took his hand (AbuFahadHand: click him / point and pull the trigger).</summary>
        public void TakeHand()
        {
            var route = EscortRoute.Instance;
            if (!CanTakeHand || route == null) return;
            Escort = EscortState.Walking;
            _along = route.Project(transform.position, out _);
            route.SetHandHeld(true);
            if (_body != null) _body.enabled = false;                              // walking side by side: no shoving
            ObjectiveGuide.Override = route.seat;
            Say("Slowly, my son. I'm with you."); _sayClear = 4f; _walkTalkTimer = 12f;
            UI.MissionHUD.ShowNotice("You are holding Abu Fahad's hand. Walk along the pavement to the ambulance.", false, 5f);
            Audio.AudioManager.Play(Audio.AudioCue.UiClick, transform.position, 0.5f);
        }

        /// <summary>The player walked into the strong water while holding his hand (CurrentDangerZone): he stops and lets go.</summary>
        public void LetGoStrongWater() { if (Escort == EscortState.Walking) LetGo(true); }

        /// <summary>He lets go and stops where he is (still on the route): the player has to come back for him.</summary>
        void LetGo(bool offRoute)
        {
            Escort = EscortState.WaitingForHand; _waitTalkTimer = 10f;
            EscortRoute.Instance?.SetHandHeld(false);
            if (_body != null) _body.enabled = true;
            SetWalking(false);
            if (ObjectiveGuide.Override == EscortRoute.Instance?.seat) ObjectiveGuide.Override = null;
            var mm = MissionManager.Instance;
            string retake = PlayerReference.IsVR ? "point at him and pull the trigger" : "click him";
            if (offRoute)
            {
                Say("No, my son! Not into that water - I can't stand in it."); _sayClear = 6f;
                if (!_offRouteRecorded && mm != null) { mm.RecordDecision("Walked into the strong water with Abu Fahad", false); _offRouteRecorded = true; }
                mm?.RaiseFeedback("SANAD: Keep Abu Fahad on the pavement - an old man must not go into strong water. Take his hand again.", false);
                UI.MissionHUD.ShowNotice("Abu Fahad let go: you stepped into the strong water. Walk back to him and " + retake + " to take his hand again.", true, 7f);
            }
            else
            {
                Say("My son, wait for me... give me your hand again."); _sayClear = 6f;
                mm?.RaiseFeedback("SANAD: Abu Fahad let go - you went too far from him. Go back and take his hand.", false);
                UI.MissionHUD.ShowNotice("Abu Fahad let go: you went too far from him. Walk back to him and " + retake + " to take his hand again.", true, 7f);
            }
            Audio.AudioManager.Play(Audio.AudioCue.Error, transform.position, 0.5f);
        }

        /// <summary>At the ambulance: he sits on the rear step and stays with the crew. Task 5 complete.</summary>
        void SitAtAmbulance(EscortRoute route)
        {
            Escort = EscortState.Seated;
            route.SetHandHeld(false);
            if (_body != null) _body.enabled = true;
            if (route.seat != null) transform.SetPositionAndRotation(route.seat.position, route.seat.rotation);
            SetWalking(false); SetSitting(true);
            if (ObjectiveGuide.Override == route.seat) ObjectiveGuide.Override = null;
            Say("Thank you, my son. I will stay here with them. Go - help the driver.");
            UI.MissionHUD.ShowNotice("Abu Fahad is safe with the ambulance crew. Task 4 complete.", false, 5f);
            _finishing = false;
            var mm = MissionManager.Instance;
            if (mm != null && mm.State.Phase == MissionPhase.EscortOwner)
            {
                Audio.AudioManager.Play(Audio.AudioCue.Success, transform.position);
                mm.CompleteObjective(ObjectiveId.EscortOwner);
            }
        }

        // ------------------------------------------------------------------ holding hands: his arm reaches to the player
        Transform _upperL, _upperR, _handL, _handR; bool _bonesSearched;

        void LateUpdate()
        {
            if (Escort != EscortState.Walking) return;
            if (!_bonesSearched)
            {
                _bonesSearched = true;
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (n.EndsWith("L UpperArm")) _upperL = t; else if (n.EndsWith("R UpperArm")) _upperR = t;
                    else if (n.EndsWith("L Hand")) _handL = t; else if (n.EndsWith("R Hand")) _handR = t;
                }
            }
            Vector3 toPlayer = PlayerReference.FeetPosition - transform.position; toPlayer.y = 0f;
            bool right = Vector3.Dot(toPlayer, transform.right) >= 0f;
            Transform upper = right ? _upperR : _upperL, hand = right ? _handR : _handL;
            if (upper == null || hand == null) return;
            Vector3 cur = hand.position - upper.position, want = HandTarget(upper.position, toPlayer) - upper.position;
            if (cur.sqrMagnitude < 0.0001f || want.sqrMagnitude < 0.0001f) return;
            upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), 0.8f) * upper.rotation;
        }

        /// <summary>The player's hand: the nearest VR controller, otherwise a point at hip height towards the player.</summary>
        Vector3 HandTarget(Vector3 shoulder, Vector3 toPlayer)
        {
            if (PlayerReference.IsVR)
            {
                Transform best = null; float bd = 1.3f;
                foreach (var n in new[] { "Left Controller", "Right Controller", "LeftHand Controller", "RightHand Controller" })
                {
                    var go = GameObject.Find(n); if (go == null) continue;
                    float d = Vector3.Distance(go.transform.position, shoulder);
                    if (d < bd) { bd = d; best = go.transform; }
                }
                if (best != null) return best.position;
            }
            Vector3 dir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.right;
            return shoulder + dir * 0.45f + Vector3.down * 0.5f;
        }

        void SetSitting(bool sitting)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters) if (p.nameHash == SittingHash) { animator.SetBool(SittingHash, sitting); break; }
        }
        static readonly int SittingHash = Animator.StringToHash("Sitting");

        /// <summary>Old Task 7 hook (kept for the old scene): stops and says a line.</summary>
        public void Arrive(string line)
        {
            SetWalking(false);
            Vector3 toPlayer = PlayerReference.FeetPosition - transform.position; toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(toPlayer);
            Say(line); _sayClear = 0f;
        }

        /// <summary>Task 7, during the fade: placed on his terrace spot, facing the street.</summary>
        public void PlaceAt(Transform spot, string line)
        {
            if (spot == null) return;
            OnTerrace = true;
            SetWalking(false);
            transform.SetPositionAndRotation(spot.position, spot.rotation);
            conversation?.Close();
            Say(line); _sayClear = 0f;
        }

        void SetWalking(bool walking)
        {
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(WalkingHash, walking);
            if (!walking && Escort != EscortState.Walking && animator != null) { animator.speed = 1f; _animPace = 1f; }   // the walk is over: clips at normal speed
        }
        static readonly int WalkingHash = Animator.StringToHash("Walking");

        /// <summary>Keeps his feet on the street / pavement (ignores his own collider, carried items and triggers).</summary>
        void SnapToGround()
        {
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 1.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<GrabbableItem>() != null) continue;
                if (h.collider.GetComponentInParent<UI.ConversationPanel>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (float.IsNegativeInfinity(best)) return;
            var p = transform.position; p.y = Mathf.Lerp(p.y, best, 0.5f); transform.position = p;
        }

        // ------------------------------------------------------------------ helpers
        static string Phase() => MissionManager.Instance != null ? MissionManager.Instance.State.Phase.ToString() : "NotStarted";

        static AIContext Context(MissionManager mm)
        {
            var ctx = new AIContext { phase = Phase(), completedObjectives = new string[0], location = "Abu Fahad's shop" };
            if (mm == null) return ctx;
            var done = new List<string>(); foreach (var o in mm.State.Completed) done.Add(o.ToString());
            ctx.completedObjectives = done.ToArray();
            ctx.mistakes = mm.State.Mistakes;
            ctx.lastDecision = mm.State.LastDecisionDescription;
            ctx.elapsedSeconds = mm.State.ElapsedSeconds;
            return ctx;
        }

        void Say(string text)
        {
            if (speech == null) return;
            speech.gameObject.SetActive(!string.IsNullOrEmpty(text));
            speech.SetText(text);
        }

        void FaceSpeechToPlayer()
        {
            if (speech == null || PlayerReference.Head == null) return;
            Vector3 look = speech.transform.position - PlayerReference.HeadPosition; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) speech.transform.rotation = Quaternion.LookRotation(look);
        }
    }
}
