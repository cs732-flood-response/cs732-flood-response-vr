using System.Collections;
using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;
using UnityEngine.XR;

namespace FloodResponse.Intro
{
    /// <summary>
    /// Stage 12b: a short intro (about 18 s) before the game, once per session (not after RESTART).
    /// The old market street on a normal calm day: dry street (no flood water, rain, debris or sparks), a bright sky and
    /// warm sun, the shops open, Abu Fahad at his shop, the young man's car PARKED at the side of the street (another spot
    /// than where it stalls later) and him walking out to it, a few people walking; soft birds and leaves only. Four slow
    /// views (high over the street, the shops with Abu Fahad and the pharmacy, the young man at his car, then the street),
    /// joined by short black fades. Stage 13 (Reem): the storm builds up gradually across all four views - a clear sunny
    /// sky first, then with each view the clouds gather and darken, the light dims and the wind grows; only at the end of
    /// the last view comes the lightning, the thunder and the first rain. Then a
    /// fade, everything is put back as built (the storm) and the game starts at the civil defense area, as before.
    /// Comfort in VR: the whole rig is moved (never the camera against the head), at a constant slow speed (under
    /// 0.5 m/s), level, with no turning during a view; each view's direction is set while the screen is black.
    /// Skip: Space or Enter (desktop), A or X (VR).
    /// </summary>
    public class IntroSequence : MonoBehaviour
    {
        [Tooltip("Off = straight into the game (as before Stage 12b).")]
        public bool playIntro = true;

        [Header("Views (start and end of each slow move; their rotation = the view direction)")]
        public Transform[] shotStart = new Transform[0];
        public Transform[] shotEnd = new Transform[0];
        public float[] shotSeconds = { 4.5f, 4.5f, 4.5f, 6.0f };

        [Header("The storm builds up (Stage 13, Reem)")]
        [Tooltip("Storm level at the start (x) and end (y) of each view: 0 = clear sunny day, 1 = the storm. It keeps growing from view to view; only the last view ends with thunder and the first rain.")]
        public Vector2[] stormRange = { new Vector2(0f, 0.1f), new Vector2(0.2f, 0.45f), new Vector2(0.5f, 0.75f), new Vector2(0.8f, 1f) };
        [Tooltip("The cloud layer (FloodResponse/IntroClouds on a big dome): clear at first, the clouds gather and darken with the storm level.")]
        public Renderer clouds;
        [Tooltip("In the last view: the lightning flash (fraction of the view), the thunder a moment later, then the first rain.")]
        [Range(0f, 1f)] public float lightningAt = 0.5f, firstRainAt = 0.6f;

        [Header("Calm day")]
        [Tooltip("Hidden during the intro (flood water, the stalled car, the driver, debris, the live board's effects...).")]
        public GameObject[] hideDuringIntro = new GameObject[0];
        [Tooltip("Shown only during the intro (the parked car, the young man, the passers-by).")]
        public GameObject[] showDuringIntro = new GameObject[0];
        public Material calmSky;
        public Light sun;
        public Color calmSunColor = new Color(1f, 0.95f, 0.86f);
        public float calmSunIntensity = 1.15f;
        public Vector3 calmSunEuler = new Vector3(48f, 120f, 0f);
        public Color calmAmbientSky = new Color(0.72f, 0.8f, 0.94f), calmAmbientEquator = new Color(0.68f, 0.68f, 0.66f), calmAmbientGround = new Color(0.4f, 0.38f, 0.35f);
        public Color calmFog = new Color(0.78f, 0.85f, 0.95f);
        public float calmFogStart = 70f, calmFogEnd = 210f;

        [Tooltip("Stage 12c: the wet ground materials (pairs with dryMaterials): the calm day shows the dry ones.")]
        public Material[] wetMaterials = new Material[0];
        public Material[] dryMaterials = new Material[0];

        public IntroAmbience ambience;

        /// <summary>True while the intro runs (other systems may wait for it).</summary>
        public static bool Running { get; private set; }
        static bool _played;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _played = false; Running = false; }

        /// <summary>A Console line when the scene has no intro at all (it was built with old builder code).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckPresent()
        {
            if (FindObjectOfType<IntroSequence>(true) == null)
                Debug.LogWarning("[Intro] This scene has no intro (no [Intro] object). Rebuild it with Flood Response > 2. Build Demo Scene.");
        }

        // saved storm state
        class Saved
        {
            public Material sky; public Color fog; public float fogStart, fogEnd;
            public Color amSky, amEq, amGround; public float sunI, sunShadow; public Color sunC; public Quaternion sunRot;
        }
        Saved _storm;
        readonly List<GameObject> _hidden = new List<GameObject>();
        readonly List<ParticleSystemRenderer> _particles = new List<ParticleSystemRenderer>();
        readonly Dictionary<AudioSource, float> _muted = new Dictionary<AudioSource, float>();
        Material _skyInstance;
        bool _calm;
        readonly List<KeyValuePair<Renderer, Material[]>> _wetRenderers = new List<KeyValuePair<Renderer, Material[]>>();

        /// <summary>Stage 12c: the road, the pavements and the lots dry (their materials before the build made them wet).</summary>
        void DryGround(bool dry)
        {
            if (dry)
            {
                _wetRenderers.Clear();
                if (wetMaterials == null || wetMaterials.Length == 0) return;
                var map = new Dictionary<Material, Material>();
                for (int i = 0; i < wetMaterials.Length && i < dryMaterials.Length; i++)
                    if (wetMaterials[i] != null && dryMaterials[i] != null) map[wetMaterials[i]] = dryMaterials[i];
                foreach (var r in FindObjectsOfType<MeshRenderer>())
                {
                    var mats = r.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && map.TryGetValue(mats[i], out var d)) { if (!changed) _wetRenderers.Add(new KeyValuePair<Renderer, Material[]>(r, (Material[])mats.Clone())); mats[i] = d; changed = true; }
                    if (changed) r.sharedMaterials = mats;
                }
            }
            else
            {
                foreach (var kv in _wetRenderers) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
                _wetRenderers.Clear();
            }
        }

        // the player rig while the intro runs
        Transform _root, _head; bool _vr;
        Vector3 _rootPos; Quaternion _rootRot, _headLocalRot;
        readonly List<Behaviour> _offBehaviours = new List<Behaviour>();
        readonly List<GameObject> _offObjects = new List<GameObject>();
        CharacterController _cc; bool _ccWasOn;
        UI.WorldTextPanel _skipLabel;
        bool _skip, _prevPrimary;

        IEnumerator Start()
        {
            if (!playIntro || _played || shotStart == null || shotStart.Length == 0)
            {
                Debug.Log("[Intro] Not played: " + (!playIntro ? "'Play Intro' is off on " + name : _played ? "already played in this session (RESTART)" : "no views set (rebuild the scene)"));
                SetShown(false); yield break;
            }
            _played = true; Running = true;
            _muting = true; MuteScene();                                            // Stage 13h: silent from the very first frame
            Debug.Log("[Intro] Starting the calm-day intro (" + shotStart.Length + " views). Skip: Space / Enter, or A / X in VR.");
            Audio.WeatherController.Paused = true;
            var fade = UI.ScreenFade.Instance;
            if (fade != null) yield return fade.FadeTo(1f, 0f);
            ApplyCalm(true);
            MuteScene();
            // wait for the rig (XR or desktop) to be chosen, behind the black screen
            for (float t = 0f; t < 3f && !Player.RigSelector.Ready; t += Time.unscaledDeltaTime) { MuteScene(); yield return null; }
            _root = PlayerReference.Root; _head = PlayerReference.Head; _vr = PlayerReference.IsVR;
            if (_root == null || _head == null)
            {
                Debug.LogWarning("[Intro] Stopped: no player rig registered after 3 s (RigSelector ready: " + Player.RigSelector.Ready + ").");
                Finish(); StopMuting(2f); if (fade != null) yield return fade.FadeTo(0f, 0.6f); yield break;
            }
            Debug.Log("[Intro] Rig ready (" + (_vr ? "XR" : "desktop") + "): playing the views.");
            if (fade != null) yield return fade.FadeTo(1f, 0f);                  // the black quad on the chosen rig's camera
            LockPlayer(true);
            ShowSkipLabel();
            if (ambience != null) ambience.StartCalm(1.5f);

            int n = Mathf.Min(shotStart.Length, shotEnd.Length);
            for (int i = 0; i < n && !_skip; i++)
            {
                bool storm = i == n - 1;
                bool stormStarts = n >= 3 && i == n - 2;                              // Stage 13h: view 3 - the storm part begins
                bool distantRoll = false;
                float d = i < shotSeconds.Length ? shotSeconds[i] : 4f;
                Vector2 kr = StormRangeOf(i, n);
                PlaceRig(shotStart[i].position, shotStart[i].rotation);
                StormBlend(kr.x, 1f);                                                  // set in the black, before the view fades in
                if (ambience != null) ambience.SetStorm(kr.x);
                if (fade != null) FadeAsync(fade, 0f, i == 0 ? 1.0f : 0.5f);
                Vector3 prev = shotStart[i].position; bool fadingOut = false, thunder = false, drops = false; float flashT = -1f;
                for (float t = 0f; t < d; t += Time.deltaTime)
                {
                    MuteScene();
                    if (SkipPressed()) { _skip = true; break; }
                    float u = t / d;
                    Vector3 p = Vector3.Lerp(shotStart[i].position, shotEnd[i].position, u);   // constant speed
                    _root.position += p - prev; prev = p;
                    // Stage 13 (Reem): the storm level grows steadily through every view - clouds gather and darken, the
                    // light dims, the wind rises; only the last view has the lightning, the thunder and the first rain
                    float k = Mathf.Lerp(kr.x, kr.y, u), flash = 1f;
                    if (stormStarts && !distantRoll && u > 0.35f)
                    {
                        distantRoll = true;                                             // far away: quiet and deep, no flash
                        Audio.AudioManager.PlayAmbient(Audio.AudioCue.Thunder, distantThunderVolume, 0.72f);
                    }
                    if (storm)
                    {
                        if (flashT < 0f && u > lightningAt) flashT = t;
                        if (flashT >= 0f)
                        {
                            float s = t - flashT;                                       // a double flicker of lightning
                            flash = s < 0.09f ? 2.6f : s < 0.16f ? 1f : s < 0.26f ? 2.0f : 1f;
                            if (!thunder && s > 0.45f) { thunder = true; Audio.AudioManager.PlayAmbient(Audio.AudioCue.Thunder, 0.7f, 0.95f); }
                        }
                        if (!drops && u > firstRainAt) { drops = true; FirstDrops(); }
                    }
                    StormBlend(k, flash);
                    if (ambience != null) ambience.SetStorm(k);
                    if (!fadingOut && t > d - (storm ? 1.0f : 0.5f) && fade != null) { fadingOut = true; FadeAsync(fade, 1f, storm ? 1.0f : 0.5f); }
                    yield return null;
                }
                if (fade != null && !_skip) while (fade.Alpha < 0.99f) yield return null;
            }
            if (_skip && fade != null)
            {
                if (_fadeCo != null) { StopCoroutine(_fadeCo); _fadeCo = null; }
                yield return fade.FadeTo(1f, 0.4f);
            }
            if (ambience != null) ambience.FadeOutAll(1.2f);
            Debug.Log(_skip ? "[Intro] Skipped - starting the game." : "[Intro] Finished - starting the game.");
            Finish();
            yield return new WaitForSeconds(0.3f);                                    // the flood scene is back, still silent and black
            StopMuting(2f);                                                           // Stage 13h: the flood sounds come in with the picture
            if (fade != null) yield return fade.FadeTo(0f, 1.0f);
        }

        Coroutine _fadeCo;
        /// <summary>One fade at a time (a new one replaces the running one).</summary>
        void FadeAsync(UI.ScreenFade fade, float alpha, float seconds)
        {
            if (_fadeCo != null) StopCoroutine(_fadeCo);
            _fadeCo = StartCoroutine(fade.FadeTo(alpha, seconds));
        }

        /// <summary>Everything back as built: the storm scene, the player at the start point, controls on.</summary>
        void Finish()
        {
            ApplyCalm(false);
            LockPlayer(false);
            if (_skipLabel != null) Destroy(_skipLabel.gameObject);
            Audio.WeatherController.Paused = false;
            Running = false;
        }

        // ---------------------------------------------------------------- calm day <-> storm
        /// <summary>Calm day on / off (also used by the review shots in the editor).</summary>
        public void ApplyCalm(bool on)
        {
            if (on == _calm) return;
            _calm = on;
            if (on)
            {
                _storm = new Saved
                {
                    sky = RenderSettings.skybox, fog = RenderSettings.fogColor, fogStart = RenderSettings.fogStartDistance, fogEnd = RenderSettings.fogEndDistance,
                    amSky = RenderSettings.ambientSkyColor, amEq = RenderSettings.ambientEquatorColor, amGround = RenderSettings.ambientGroundColor,
                };
                if (sun != null) { _storm.sunI = sun.intensity; _storm.sunC = sun.color; _storm.sunRot = sun.transform.rotation; _storm.sunShadow = sun.shadowStrength; }
                _hidden.Clear();
                foreach (var g in hideDuringIntro) if (g != null && g.activeSelf) { g.SetActive(false); _hidden.Add(g); }
                _particles.Clear();
                foreach (var pr in FindObjectsOfType<ParticleSystemRenderer>())
                    if (pr.enabled && !pr.transform.IsChildOf(transform)) { pr.enabled = false; _particles.Add(pr); }
                SetShown(true);
                DryGround(true);
                UI.MissionHUD.Hidden = true; ObjectiveGuide.Hidden = true;        // Stage 12c: no task bar, no markers
                if (calmSky != null) { _skyInstance = new Material(calmSky); RenderSettings.skybox = _skyInstance; }
                StormBlend(0f, 1f);
            }
            else
            {
                foreach (var g in _hidden) if (g != null) g.SetActive(true);
                _hidden.Clear();
                foreach (var pr in _particles) if (pr != null) pr.enabled = true;
                _particles.Clear();
                SetShown(false);
                DryGround(false);
                UI.MissionHUD.Hidden = false; ObjectiveGuide.Hidden = false;
                RenderSettings.skybox = _storm.sky; RenderSettings.fogColor = _storm.fog;
                RenderSettings.fogStartDistance = _storm.fogStart; RenderSettings.fogEndDistance = _storm.fogEnd;
                RenderSettings.ambientSkyColor = _storm.amSky; RenderSettings.ambientEquatorColor = _storm.amEq; RenderSettings.ambientGroundColor = _storm.amGround;
                if (sun != null) { sun.intensity = _storm.sunI; sun.color = _storm.sunC; sun.transform.rotation = _storm.sunRot; sun.shadowStrength = _storm.sunShadow; }
                if (_skyInstance != null) { if (Application.isPlaying) Destroy(_skyInstance); else DestroyImmediate(_skyInstance); _skyInstance = null; }
            }
        }

        void SetShown(bool on)
        {
            foreach (var g in showDuringIntro) if (g != null) g.SetActive(on);
            if (clouds != null) clouds.gameObject.SetActive(on);
        }

        /// <summary>The storm level range of view i of n (the last view always ends at 1).</summary>
        Vector2 StormRangeOf(int i, int n)
        {
            if (stormRange != null && i < stormRange.Length) return stormRange[i];
            float a = n > 1 ? i / (float)n : 0f, b = n > 0 ? (i + 1) / (float)n : 1f;
            return new Vector2(a, b);
        }

        /// <summary>Review shots (editor): the calm-day scene at the storm level view i shows near its end.</summary>
        public void PreviewView(int i)
        {
            int n = Mathf.Max(1, Mathf.Min(shotStart.Length, shotEnd.Length));
            var kr = StormRangeOf(i, n);
            StormBlend(Mathf.Lerp(kr.x, kr.y, 0.8f), 1f);
        }

        static readonly int CoverId = Shader.PropertyToID("_Cover"), DarkId = Shader.PropertyToID("_Dark");
        MaterialPropertyBlock _cloudProps;

        /// <summary>k = 0 the calm day, 1 the storm's light (the sky darkens and clouds over; the storm sky itself comes back
        /// in the black). flash > 1 = lightning.</summary>
        void StormBlend(float k, float flash)
        {
            if (clouds != null)
            {
                if (_cloudProps == null) _cloudProps = new MaterialPropertyBlock();
                clouds.GetPropertyBlock(_cloudProps);
                // Stage 13b: broken clouds through views 2-3 (cover up to about 0.8), closing to overcast only in view 4
                _cloudProps.SetFloat(CoverId, Mathf.Clamp01(k * 1.08f));
                float dark = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, k));
                _cloudProps.SetFloat(DarkId, flash > 1.01f ? dark * 0.3f : dark);       // the lightning lights the clouds up
                clouds.SetPropertyBlock(_cloudProps);
            }
            if (_storm == null) return;
            RenderSettings.fogColor = Color.Lerp(calmFog, _storm.fog * 0.85f, k);
            RenderSettings.fogStartDistance = Mathf.Lerp(calmFogStart, _storm.fogStart, k);
            RenderSettings.fogEndDistance = Mathf.Lerp(calmFogEnd, _storm.fogEnd, k);
            RenderSettings.ambientSkyColor = Color.Lerp(calmAmbientSky, _storm.amSky * 0.8f, k) * Mathf.Min(flash, 1.6f);
            RenderSettings.ambientEquatorColor = Color.Lerp(calmAmbientEquator, _storm.amEq * 0.8f, k);
            RenderSettings.ambientGroundColor = Color.Lerp(calmAmbientGround, _storm.amGround * 0.8f, k);
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(calmSunIntensity, _storm.sunI * 0.7f, k) * flash;
                sun.color = Color.Lerp(calmSunColor, _storm.sunC, k);
                // Stage 13d (shot 46c: a sunset-orange glow at the horizon): the sun keeps its high calm-day angle - the sky
                // draws its glow where the sun is, and the storm scene's sun is lower. It only dims and its shadows soften.
                sun.transform.rotation = Quaternion.Euler(calmSunEuler);
                sun.shadowStrength = Mathf.Lerp(0.75f, _storm.sunShadow, k);
            }
            if (_skyInstance != null)
            {
                // Stage 13d: darker and greyer, never redder - a thick atmosphere turns the horizon orange like a sunset
                if (_skyInstance.HasProperty("_Exposure")) _skyInstance.SetFloat("_Exposure", Mathf.Lerp(1.25f, 0.35f, k) * Mathf.Min(flash, 1.5f));
                if (_skyInstance.HasProperty("_SkyTint")) _skyInstance.SetColor("_SkyTint", Color.Lerp(new Color(0.5f, 0.55f, 0.65f), new Color(0.4f, 0.42f, 0.45f), k));
                if (_skyInstance.HasProperty("_AtmosphereThickness")) _skyInstance.SetFloat("_AtmosphereThickness", Mathf.Lerp(0.9f, 0.7f, k));
                if (_skyInstance.HasProperty("_GroundColor")) _skyInstance.SetColor("_GroundColor", Color.Lerp(new Color(0.45f, 0.43f, 0.4f), new Color(0.3f, 0.31f, 0.33f), k));
                if (_skyInstance.HasProperty("_SunSize")) _skyInstance.SetFloat("_SunSize", Mathf.Lerp(0.04f, 0f, k));
            }
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>The first raindrops: the rain comes back (the splashes on the flood water stay off until the game).</summary>
        void FirstDrops()
        {
            foreach (var pr in _particles)
                if (pr != null && pr.name.Contains("Rain") && !pr.name.Contains("Splash")) pr.enabled = true;
        }

        // ---------------------------------------------------------------- sound
        [Header("Sound")]
        [Tooltip("Stage 13h: one far-off thunder roll early in view 3, when the storm part begins (the loud one comes with the lightning in view 4).")]
        [Range(0f, 1f)] public float distantThunderVolume = 0.3f;

        bool _muting;

        /// <summary>Stage 13h: muted every frame from the intro's first frame until the game's picture fades in, including the
        /// black fades between views. LateUpdate runs after every other script's Start and Update in the same frame, so a
        /// sound that starts anywhere is muted before it is heard.</summary>
        void LateUpdate() { if (_muting) MuteScene(); }

        /// <summary>Every scene sound (rain loop, rushing water, the doorway inflow, the sparks' buzz, the siren, one-shots...)
        /// is silenced for the intro. Only two kinds stay: the intro's own (birds, leaves, street hum, wind - children of this
        /// object) and the AudioManager's ambient one-shot player (the thunder). Stage 13h: the whole AudioManager object was
        /// exempt before, and the steady rain loop sits on that same object, so the rain was heard on the calm day.</summary>
        void MuteScene()
        {
            if (!Application.isPlaying) return;
            var thunder = Audio.AudioManager.AmbientOneShots;
            foreach (var s in FindObjectsOfType<AudioSource>())
            {
                if (s.mute || _muted.ContainsKey(s) || s.transform.IsChildOf(transform)) continue;
                if (thunder != null && s == thunder) continue;
                _muted[s] = s.volume; s.mute = true;
            }
        }

        /// <summary>Ends the intro's silence: the scene sounds fade in over 'seconds'.</summary>
        void StopMuting(float seconds)
        {
            if (!_muting) return;
            _muting = false;
            UnmuteScene(seconds);
        }

        void OnDisable() { if (_muting) StopMuting(0.5f); }                         // never leave the game silent

        void UnmuteScene(float seconds)
        {
            var list = new List<KeyValuePair<AudioSource, float>>();
            foreach (var kv in _muted)
            {
                if (kv.Key == null) continue;
                kv.Key.mute = false;
                // a source whose own script sets its volume every frame (it was 0 when muted, e.g. the doorway pour):
                // left to that script; the others fade in from silence
                if (kv.Value > 0f) { kv.Key.volume = 0f; list.Add(kv); }
            }
            _muted.Clear();
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(RampUp(list, seconds));
            else foreach (var kv in list) kv.Key.volume = kv.Value;
        }

        IEnumerator RampUp(List<KeyValuePair<AudioSource, float>> list, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                foreach (var kv in list) if (kv.Key != null) kv.Key.volume = kv.Value * t / seconds;
                yield return null;
            }
            foreach (var kv in list) if (kv.Key != null) kv.Key.volume = kv.Value;
        }

        // ---------------------------------------------------------------- the player rig
        void LockPlayer(bool locked)
        {
            if (_root == null) return;
            if (locked)
            {
                _rootPos = _root.position; _rootRot = _root.rotation; _headLocalRot = _head.localRotation;
                _offBehaviours.Clear(); _offObjects.Clear();
                var desk = _root.GetComponent<Player.DesktopRig>();
                if (desk != null && desk.enabled) { desk.enabled = false; _offBehaviours.Add(desk); }
                var overlay = _root.Find("DesktopOverlay");
                if (overlay != null && overlay.gameObject.activeSelf) { overlay.gameObject.SetActive(false); _offObjects.Add(overlay.gameObject); }
#if XRI_PRESENT
                foreach (var lp in _root.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.LocomotionProvider>())
                    if (lp.enabled) { lp.enabled = false; _offBehaviours.Add(lp); }
#endif
                _cc = _root.GetComponentInChildren<CharacterController>();
                _ccWasOn = _cc != null && _cc.enabled;
                if (_cc != null) _cc.enabled = false;                                // the rig is placed directly
            }
            else
            {
                _root.SetPositionAndRotation(_rootPos, _rootRot);
                if (!_vr) _head.localRotation = Quaternion.identity;                // DesktopRig starts its pitch at 0
                foreach (var b in _offBehaviours) if (b != null) b.enabled = true;
                foreach (var g in _offObjects) if (g != null) g.SetActive(true);
                if (_cc != null && _ccWasOn) _cc.enabled = true;
                Physics.SyncTransforms();
            }
        }

        /// <summary>Puts the head at 'pos' looking along 'look' (VR: only the heading; the player looks around freely).</summary>
        void PlaceRig(Vector3 pos, Quaternion look)
        {
            float headYaw = _head.eulerAngles.y, want = look.eulerAngles.y;
            _root.RotateAround(_head.position, Vector3.up, Mathf.DeltaAngle(headYaw, want));
            if (!_vr) _head.localRotation = Quaternion.Euler(look.eulerAngles.x, 0f, 0f);
            _root.position += pos - _head.position;
        }

        void ShowSkipLabel()
        {
            var fade = UI.ScreenFade.Instance;
            _skipLabel = UI.WorldTextPanel.Create("Intro skip hint", _head, new Vector3(0f, -0.42f, 1.5f), Quaternion.identity, 1.0f, 0.12f, 20, new Color(0f, 0f, 0f, 0.35f));
            _skipLabel.SetText(_vr ? "Press A or X to skip" : "Press SPACE to skip");
            if (fade != null && fade.textMaterial != null) _skipLabel.text.fontSharedMaterial = fade.textMaterial;
            _skipLabel.text.alignment = TMPro.TextAlignmentOptions.Center;
            _skipLabel.background.raycastTarget = false;
        }

        bool SkipPressed()
        {
            bool key = false;
#if ENABLE_INPUT_SYSTEM && INPUTSYSTEM_PRESENT
            var k = UnityEngine.InputSystem.Keyboard.current;
            key = k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            key = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
            bool primary = false;
            foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var dev = InputDevices.GetDeviceAtXRNode(node);
                if (dev.isValid && dev.TryGetFeatureValue(CommonUsages.primaryButton, out bool b) && b) primary = true;
            }
            bool pressed = primary && !_prevPrimary;
            _prevPrimary = primary;
            return key || pressed;
        }
    }
}
