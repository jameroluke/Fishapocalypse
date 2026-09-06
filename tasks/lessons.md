# Project Lessons

- When gameplay randomness needs tuning, expose every relevant range, weight, seed, toggle, and pool/streaming capacity as validated `[SerializeField]` data instead of leaving balancing constants hard-coded.
- Keep an Inspector-configurable obstacle-free starting depth below the grapple; apply it to both soft hazards and hard obstacles during initial and streamed generation, and reset it for every run.
- For shootout camera priority, "focus on the fish closest to the water" means continuously re-evaluate all eligible fish and retarget whenever another fish becomes closer; do not keep a stable lock until resolution unless explicitly requested.
- To frame the descending grapple above screen center, offset the camera below the grapple; verify the resulting viewport position rather than interpreting camera movement as subject movement.
- Validate camera framing separately for descent and fast reel-in, including lateral limits and the surface. During reel-in, track the rendered grapple on both axes without descent offsets, surface clamps, or smoothing lag that can move it off-screen.
- When entering reel follow, ease the camera-to-grapple framing offset to zero with a configurable duration. Preserve immediate tracking of grapple movement instead of snapping or smoothing the moving target itself.
- Verify reel centering in world space against the surface/line anchor as well as camera viewport space. A camera following an off-axis hook can center it on screen while leaving the fishing line diagonal; test descent from both lateral sides and return to the anchor.
- When a HUD element is requested in the existing Canvas, author and serialize it in the scene hierarchy so its layout and styling remain editable in Unity; do not rely only on runtime-generated UI.
