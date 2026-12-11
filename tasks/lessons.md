# Project Lessons

- The Fishapocalypse grapple has three hook prongs. Preserve that three-pronged design in asset prompts instead of describing a single fishing hook.

- When writing game asset image prompts, specify pixel resolution, subject size within the canvas, and the requested background; use explicit transparent alpha background wording for clear-background assets.

- Treat missing gameplay HUD components and failed scene binding tests as functional defects: trace their button listeners and phase updates before calling them unrelated. After a script rename, verify serialized scene references resolve and test the actual UI click path, not just the controller method.

- When gameplay randomness needs tuning, expose every relevant range, weight, seed, toggle, and pool/streaming capacity as validated `[SerializeField]` data instead of leaving balancing constants hard-coded.
- When replacing planned weapons, update combat, shop labels/products, saved unlock migration, selection, upgrades, and crosshair together; an unlock entry alone is not an implemented weapon.
- Keep an Inspector-configurable obstacle-free starting depth below the grapple; apply it to both soft hazards and hard obstacles during initial and streamed generation, and reset it for every run.
- For shootout camera priority, "focus on the fish closest to the water" means continuously re-evaluate all eligible fish and retarget whenever another fish becomes closer; do not keep a stable lock until resolution unless explicitly requested.
- During airborne follow, ease only the initial framing offset and track the rendered fish movement directly. Damping a moving target creates persistent lag, especially with fast launches and low gravity; verify sustained ascent, descent, and target switches in viewport space.
- To frame the descending grapple above screen center, offset the camera below the grapple; verify the resulting viewport position rather than interpreting camera movement as subject movement.
- Validate camera framing separately for descent and fast reel-in, including lateral limits and the surface. During reel-in, track the rendered grapple on both axes without descent offsets, surface clamps, or smoothing lag that can move it off-screen.
- When entering reel follow, ease the camera-to-grapple framing offset to zero with a configurable duration. Preserve immediate tracking of grapple movement instead of snapping or smoothing the moving target itself.
- Verify reel centering in world space against the surface/line anchor as well as camera viewport space. A camera following an off-axis hook can center it on screen while leaving the fishing line diagonal; test descent from both lateral sides and return to the anchor.
- When a HUD element is requested in the existing Canvas, author and serialize it in the scene hierarchy so its layout and styling remain editable in Unity; do not rely only on runtime-generated UI.
- Organize Harbor Shop products into Hook, Pistol, Shotgun and Laser grids. Hide a locked weapon's upgrade cards until its unlock is owned, and refresh the active tab immediately after purchasing the unlock.
- For tiered Harbor Shop upgrades, render one progressive card per upgrade category. Derive its current value, next tier, price, and MAXED state from the catalog and owned tier instead of authoring one card per tier.
- For portrait conversion, validate UI legibility and gameplay-object proportions together at the actual target aspect. Do not solve oversized world objects by zooming out so far that the hook/fish become tiny, and do not treat Canvas fit alone as readable typography; compare screenshots before saving.
- In the browser port, resize encounters at their shared world dimensions so the Canvas art, collision bounds, spawn clearance, and tutorial highlights stay aligned. Verify an avoidable route at the deepest map and inspect the result at phone size.
- When replacing browser fish or hazard art, decode the exported WebP to verify alpha and gutters in every frame. Preserve the sprite row order and update the measured bounds, since local files can block Canvas pixel reads. Check the visible silhouettes in both the dive and the shootout.
- When a browser sprite looks blurry at gameplay size, repack from the original art and check the Canvas backing resolution on high-density displays. Preserve its logical size, anchor, and collision geometry.
- Put browser progress controls in the Debug menu and pause the run while it is open. Verify that granting map access preserves completion status, and require confirmation before resetting a save or discarding an active run.
- Use a public game link for remote phone play. Verify the hosted page serves the current build over the internet.
- When diagnosing a full hook, check catch capacity and depth separately. Verify that the hook holds its fish limit and automatically reels at the map floor or after hitting a hard obstacle.
- Give players a visible Reel In choice when the hook is full. Test early payout separately from the map clear and verify the control responds to touch.
- Keep routine HTML changes local for review. Push to GitHub Pages only when the user explicitly asks to push or publish the current changes.
- When a player rejects icon options, vary the subject, silhouette, and color palette across the next set. Preview the candidates at favicon size and wait for the player's choice before using one in the game.
- When a player supplies a reference for an icon revision, identify its specific rendering traits and apply them to original FishApocalypse subjects. Check whether the silhouette still reads at 16 and 32 pixels.
- When an icon needs to represent gameplay, use the game's own palette and equipment shapes. Show each requested action in the composition and check that its main cues are distinct at favicon size.
- For the FishApocalypse icon, represent aiming with a crosshair on the airborne fish and preserve the three-prong grapple as the fishing cue.
