# Project Lessons

- When gameplay randomness needs tuning, expose every relevant range, weight, seed, toggle, and pool/streaming capacity as validated `[SerializeField]` data instead of leaving balancing constants hard-coded.
- Keep an Inspector-configurable obstacle-free starting depth below the grapple; apply it to both soft hazards and hard obstacles during initial and streamed generation, and reset it for every run.
- For shootout camera priority, "focus on the fish closest to the water" means continuously re-evaluate all eligible fish and retarget whenever another fish becomes closer; do not keep a stable lock until resolution unless explicitly requested.
- When a HUD element is requested in the existing Canvas, author and serialize it in the scene hierarchy so its layout and styling remain editable in Unity; do not rely only on runtime-generated UI.
