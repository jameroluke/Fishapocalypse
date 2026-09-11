The fish and obstacle sheets use 320 x 320 pixel cells, six frames per row,
read left to right and top to bottom. Their original source images are preserved
in each sheet's Source~ directory (excluded from Unity's asset import).

Fish rows: Small Fry A, B, C, D, E; Medium Swimmer A, B, C.
Obstacle rows: Old Tire, Paper Scrap, Plastic Bag, Tin Can, Naval Mine, Reef Wall,
Rock Shelf.

All 15 encounter prefabs use an Animated Visual child with a SpriteRenderer and
Animator. Clips and controllers are in Art/Animations/Encounters. Fish play at
10 fps, loose obstacles at 6 fps, and reef/rock obstacles at 4 fps. Each clip
animates only the sprite; movement, colliders, catch/reel scale, and airborne
physics remain on the prefab root. Pool reactivation restarts the loop.

To rebuild, use Fishapocalypse > Apply Encounter Sprite Art outside Play Mode.
This repacks the original Source~ images, updates the sprite slices through
Unity's importer while preserving their IDs, and rewrites the clips/controllers
and prefab visuals. Repacking preserves every nontransparent pixel and adds
transparent cell borders. Edit Source~ when replacing the source artwork;
rebuilding overwrites edits to the packed PNGs and authored animation settings.
