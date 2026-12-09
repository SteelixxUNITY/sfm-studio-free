SOURCE FLEX ANIMATION BRIDGE v9

IMPORTANT CLEANUP FIRST
-----------------------
Your current compiler error shows a duplicate SourceFlexControls class. The previous package added another SourceFlexControls.cs while your project already had one.

Delete the duplicate file that the compiler points at if it is the extra animation package copy:
    Assets/MDLUnityImporter/SourceFlexControls.cs

KEEP your original SourceFlexControls.cs that already drives the imported Source facial sliders.
Do NOT install another SourceFlexControls.cs from an animation package.

INSTALL
-------
Copy Runtime/SourceFlexAnimationChannel.cs and Runtime/SourceFlexAnimationBridge.cs anywhere outside an Editor folder.
Copy Editor/SourceFlexAnimationBridgeEditor.cs and Editor/SourceFlexAnimationTools.cs into an Editor folder.

There is intentionally NO SourceFlexControls.cs in this package.

USE
---
1. Let Unity finish compiling with no red errors.
2. Select the character root that already has Source Flex Controls.
3. Use:
   Tools > SFM > Model Importer > Source Flex > Setup Animation Bridge
4. A new hierarchy appears:
   Character
      Source Flex Animation Channels
         lid_raiser [0]
         lid_droop [1]
         ...
5. Select a channel object. Its Left / Right / N-Way floats are ordinary serialized component properties.
6. Open Window > Animation > Animation, select your clip, turn on Record, and key those channel floats.
7. The bridge copies the keyed values into the ORIGINAL SourceFlexControls uiControls and invokes its normal flex evaluation.

WHY THIS VERSION
----------------
It does not replace, subclass, or duplicate SourceFlexControls. It is a compatibility bridge for the controller already in your project.


DMX / SFM SESSION IMPORT
------------------------
The DMX importer also supports SFM session scene files. See DMX_IMPORTER.txt for the full workflow,
settings, imported asset types, and known limitations. The upgraded Unity 2022 window includes a
Console Tools-style dark/gold layout, BSP world-geometry/material conversion with optional colliders,
DMX transform/flex/camera/light timeline baking, a runtime Play/Pause/Stop/Seek controller, shot
markers, and DSP-scheduled sound cues. Source 1 model/material/particle resolution remains part of the
existing pipeline. This is a best-effort direct-DMX importer, not a full Source Filmmaker graph/constraint
runtime; the documented limitations and validation notes are in DMX_IMPORTER.txt.
