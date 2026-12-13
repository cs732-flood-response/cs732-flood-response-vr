"""Rule-based mock of SANAD.

Used (a) when MODE=mock so the team can demo without an API key, and (b) automatically when the live LLM call
fails. The Unity client has an equivalent offline fallback (FallbackKnowledgeBase.cs) for when the backend
itself is unreachable: LLM -> backend mock -> in-headset fallback.
"""
from __future__ import annotations

from .knowledge import PHASE_GUIDANCE

# "Who should I rescue first?" - the two people (Reem, Stage 10): Abu Fahad before the driver (after the power is cut)
WHO_FIRST_KEYWORDS = ("rescue first", "save first", "help first", "who first", "who to rescue", "who to save",
                      "who should i rescue", "who should i save", "who should i help", "driver or abu",
                      "abu fahad or the driver", "abu fahad or driver", "which person")
WHO_FIRST = ("Cut the power first. The driver is safe on the roof for now. "
             "Abu Fahad is old and near the electricity, so he comes first. Then rescue the driver.")

_RULES: list[tuple[tuple[str, ...], str]] = [
    (("real", "emergency", "911", "998", "actual flood", "my house"),
     "This is a training simulation. In a real emergency in Saudi Arabia call 911 and follow Civil Defense instructions."),
    # before the driver rule: "who should I rescue first?" contains "rescue"
    (WHO_FIRST_KEYWORDS, WHO_FIRST),
    # before the Abu Fahad conversation rule: "take Abu Fahad to the ambulance" also contains "abu fahad"
    (("take abu fahad", "his hand", "hold his hand", "escort", "ambulance", "walk him", "bring abu fahad"),
     "Take Abu Fahad's hand and walk him back along the pavement, buildings on your right, to the ambulance beside the Civil Defense truck. Follow the yellow arrow, never into the strong water."),
    (("driver", "rescue", "lifebuoy", "buoy", "trapped", "drowning", "pull him", "car roof"),
     "Throw, don't go. Take the lifebuoy from the Civil Defense truck, stand under the red PHARMACY sign beside the car, throw it to the driver and pull him across to you."),
    (("wade", "walk through", "cross the water", "deep", "fast water", "current", "cross", "strong water"),
     "Never walk into moving water: 30 cm can sweep an adult away. Stay on the pavements, keep away from the strong water around the car and throw the lifebuoy instead."),
    (("sandbag", "which bag", "bag", "barrier", "gap", "doorway"),
     "Use the filled 20 kg bags marked OK: 2 on the marked spots at each pharmacy door, 4 in total. The pile is on the lot beside the red PHARMACY sign. The torn bag washes out and the empty bag floats away."),
    (("breaker", "switch", "order", "sequence", "electric", "board", "fuse", "power", "spark"),
     "Breaker order is C, then B, then A: main supply off, then the generator transfer, then the shop circuits. Do not enter water near a live board."),
    (("hazard", "first", "priority", "urgent", "drain", "assess", "most important", "what is wrong", "what's wrong"),
     "Handle the live electrical board at the shop first: electricity in water kills in seconds. Then Abu Fahad, then the driver; the drain comes later."),
    (("abu fahad", "owner", "shopkeeper", "old man", "convince", "persuade", "refuse", "leave his shop"),
     "Be respectful with Abu Fahad, no orders or threats. Give him a real reason: the water is rising, the wave is coming, and his life matters more than his goods."),
    (("pharmacy", "safe", "crescent", "upstairs", "floor", "terrace", "finish", "end", "complete", "where do i go"),
     "The safe floor is the pharmacy terrace, with the red crescent. After the sandbags, go back to the driver under the red PHARMACY sign and go up together. Abu Fahad stays with the ambulance crew."),
    (("time", "timer", "wave", "how long", "hurry", "rain", "water rising"),
     "The main flood wave is expected in about 20 minutes; the bar at the top of your view shows the time left. A wrong decision costs time. Work steadily."),
    (("control", "move", "grab", "teleport", "turn", "button", "trigger", "grip", "how do i", "radio", "details"),
     "On the PC: mouse to look, WASD to move, click to use, R for the radio, H for task details. On Quest: left stick moves, trigger selects, grip grabs, Y radio, X task details."),
    (("score", "points", "rank"),
     "You earn 15 points per task and 5 per correct decision, lose 5 per mistake, and get 10 bonus points under six minutes."),
]


def mock_answer(question: str, phase: str | None, mistakes: int = 0) -> str:
    q = (question or "").lower()
    for keywords, answer in _RULES:
        if any(k in q for k in keywords):
            return answer
    if any(w in q for w in ("next", "what should i do", "what now", "help", "stuck", "hint")):
        return PHASE_GUIDANCE.get(phase or "", PHASE_GUIDANCE["NotStarted"])
    guidance = PHASE_GUIDANCE.get(phase or "", "Follow the task shown at the top of your view.")
    return "I don't have that in the field guide. Current guidance: " + guidance
