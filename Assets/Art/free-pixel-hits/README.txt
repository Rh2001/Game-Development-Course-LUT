FREE PIXEL HITS
3 one-shot hit effects at 32, 48 and 64 px: a hit spark, a blunt hit and a
dust puff

What's in here
  spark/      hit spark: a four-point flash, a ring and sparks thrown
              every way. The everyday hit. (white)
  punch/      blunt hit: a spiky burst with a hot middle, then speed
              lines flying off it. Fists, clubs, a thrown rock. (gold)
  dust/       dust puff: a low bank of dust spreads along the ground,
              lifts and thins into wisps. Landings, falls, footsteps. (tan)
  rpg-maker/  all three as ready battle animations for RPG Maker MV and
              MZ, 9 in all, and a page that adds them to your project

Each one comes at 32, 48 and 64 px. That's 9 sheets.

They all play once. Don't loop them.
  32 px: 10 frames   48 px: 12 frames   64 px: 14 frames, all at 20 fps
  (half a second to 0.7 s: hits are quick)
Each size is drawn at that size, not scaled up or down.

Where they sit: the hit spark and the blunt hit play on the point of
impact, which is the middle of the frame. Put the frame's middle where the
blow lands; the JSON's origin is that point. The dust puff sits on the
ground: the ground line is the frame's bottom edge and the JSON's origin
is its bottom middle. Draw the effect after the character so it sits on
top.

Every effect is a PNG sheet (one row, transparent background) with a JSON
file and a Godot SpriteFrames file (.tres) of the same name next to it,
and a frames/ folder with each frame as its own PNG. The JSON has the frame
size, frame count, fps, columns and rows, each frame's x/y, the colors and
the origin. File names say the effect, color and size: spark-white-48.png
is 48 x 48 per frame.

Godot 4
  AnimatedSprite2D: drag the .tres onto Sprite Frames. It already has the
  frames and the fps, with loop off. Keep the .tres next to its PNG.
  Or Sprite2D: Texture = the PNG, Animation > Hframes = the "columns" value
  in the JSON, Vframes = 1, and animate the frame property.
  Set Texture Filter to Nearest or they'll look blurry.
  To line up the origin, set the sprite's Offset to
  (frame_width / 2 - origin.x, frame_height / 2 - origin.y).

Unity
  Import the PNG, Texture Type: Sprite, Sprite Mode: Multiple, Filter Mode:
  Point, Compression: None. Sprite Editor > Slice > Grid By Cell Size, using
  frame_width and frame_height from the JSON, with the pivot at Center
  (Bottom for dust).

GameMaker
  Create a sprite. In its Image Editor, choose Image > Import Strip Image.
  Use frame_count for the number of frames and the number per row. Set the
  frame size from frame_width and frame_height. Use zero offsets and gaps.
  Where frames/ contains numbered PNGs for this sheet, you can import
  those in order instead.
  Set the sprite speed to fps from the JSON in Frames per second.
  Use the JSON's origin.x and origin.y when provided.
  For loop: false, use a separate effect object with this sprite. In its
  Other > Animation End event, call instance_destroy(); to end the effect.
  For loop: true, leave the effect looping.

Defold
  Make a Tile Source from the PNG. Use frame_width and frame_height
  from the JSON for Tile Width and Tile Height. Leave margin and spacing
  at zero. Select the animation, called anim by default.
  In Frames, enter 1-N, using frame_count for N. For 12 frames, enter
  1-12. Set Fps from fps. Choose Loop Forward when loop is true and
  Once Forward when it is false.
  In an older editor with Start Tile and End Tile, use 1 and frame_count.
  On the Sprite component, set Image to the Tile Source and select
  the animation in Default Animation.

RPG Maker MV and MZ
  The rpg-maker folder has every effect as a ready animation: 9 in
  all, 3 at each of 32, 48 and 64 px, named like "Hit Spark White 64".
  Each is a sheet for img/animations (192 px cells, the art scaled
  up 3 times with hard pixels) and a database entry.
  The hit spark and the blunt hit play on the middle of the target; the
  dust puff sits at its feet. 32 px fits battlers about 64 px tall,
  48 px about 96 and 64 px about 128.
  Save and close your project, open rpg-maker/add-to-project.html in
  Chrome or Edge, tick the sizes and effects you want, and choose your
  project folder. It backs up your Animations.json, adds them after
  your last animation and lists their numbers. Then set a skill's or
  item's Animation to one of them. Add more sizes later and it updates
  the ones already there instead of adding copies. In Firefox or
  Safari the same page walks you through copying the sheets and
  swapping in a new Animations.json. MZ needs version 1.4.0 or later;
  MV works as is.

License
  Use them in any game or project, commercial included, and edit them as you
  like. Don't sell or share the files themselves as assets. Credit is
  welcome, not required. See LICENSE.txt.

The full pack
  Pixel Hit & Impact Effects, $2.99: eight hits (these three plus a
  heavy impact, a clash of blades, a pierce, a ground shock and a
  splat), three colors each, grayscale copies for palette swaps, and 72
  RPG Maker animations.
  https://cs5475.itch.io/pixel-hit-and-impact-effects

How they were made
  Drawn by code: Puff's engine (my pixel effect tool). Shapes and paths
  placed by math and seeded random numbers, then snapped to the palette.
  No generative AI made the pictures.
  Another free pack with 30 more (fireballs, hit sparks, magic):
  https://cs5475.itch.io/free-pixel-effects
