// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Runtime.CompilerServices;

// The Pro tools build on the Free importers, styles and window helpers.
[assembly: InternalsVisibleTo("SfmStudio.Editor")]          // the Pro DLL people download
[assembly: InternalsVisibleTo("SfmStudio.VRChat")]          // the Pro VRChat tools DLL (loads only with the VRChat SDK)
[assembly: InternalsVisibleTo("SfmStudio.Eyes")]            // the eye tools (Free + Pro)
[assembly: InternalsVisibleTo("SfmStudio.VRChat.Avatar")]   // the VRChat avatar converter (Free + Pro, loads only with the VRChat SDK)
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]    // the Pro source in the owner's own project
