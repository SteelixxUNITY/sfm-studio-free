// Source "render_animated_sprites" / "render_sprite_trail", replayed from a baked Source simulation
// (see SourceBakedTimeline.cginc). Every particle the Source runtime produced is drawn with its exact position,
// radius, colour, alpha, rotation and sprite-sheet frame, so bursts, children, forces and fades match SFM.
// Material values below "Source material" are the original SpriteCard settings. Script-free (VRChat PC safe).
Shader "Source/Baked Timeline Sprites"
{
    Properties
    {
        [Header(Quick edit . 1 means as converted)]
        _SizeMul ("Size", Range(0, 10)) = 1
        _AlphaMul ("Opacity", Range(0, 4)) = 1
        _SpeedMul ("Playback speed", Range(0, 4)) = 1

        [Header(Extra settings . these defaults change nothing)]
        _SpreadMul ("Spread", Range(0, 5)) = 1
        _SizeStart ("Size at birth", Range(0, 5)) = 1
        _SizeEnd ("Size at death", Range(0, 5)) = 1
        _FadeInTime ("Fade in (part of life)", Range(0, 1)) = 0
        _FadeOutTime ("Fade out (part of life)", Range(0, 1)) = 0
        _Density ("Amount of particles", Range(0, 1)) = 1
        _Spin ("Extra spin (degrees per second)", Range(-720, 720)) = 0
        _Wind ("Push (world metres per second)", Vector) = (0,0,0,0)
        _Gravity ("Gravity (metres per second squared)", Range(-10, 10)) = 0
        _NoiseAmount ("Wobble (metres)", Range(0, 2)) = 0
        _NoiseSpeed ("Wobble speed", Range(0, 20)) = 3
        _FlickerAmount ("Flicker", Range(0, 1)) = 0
        _FlickerSpeed ("Flicker speed", Range(0, 60)) = 12
        _HueShift ("Hue shift (degrees)", Range(-180, 180)) = 0
        _Saturation ("Saturation", Range(0, 3)) = 1
        _Brightness ("Brightness", Range(0, 4)) = 1
        _Recolor ("Recolour to", Color) = (1,1,1,1)
        _RecolorAmount ("Recolour amount", Range(0, 1)) = 0

        [Header(Baked simulation . written by the converter)]
        [NoScaleOffset] _HeadTex ("Particle headers", 2D) = "black" {}
        [NoScaleOffset] _BakeTex ("Particle samples", 2D) = "black" {}
        [NoScaleOffset] _SheetLUT ("Sprite sheet table", 2D) = "black" {}
        _SheetRows ("Sheet sequences", Float) = 0
        _Count ("Particles", Float) = 0
        _Texels ("Texels per sample", Float) = 3
        _Step ("Seconds per sample", Float) = 0.0416667
        _Loop ("Loop length (0 = play once)", Float) = 0
        _Duration ("Effect length (seconds)", Float) = 1
        [Enum(Particle Age,0,Unity Time,1)] _Clock ("Clock", Float) = 0
        [Toggle] _Stretch ("Positions follow the beam length", Float) = 0
        [Toggle] _World ("World space . particles stay where they were born", Float) = 0
        [NoScaleOffset] _TickTex ("World carriers . particles per tick", 2D) = "black" {}
        _Tick ("World carrier interval (seconds)", Float) = 0.0416667
        _Ticks ("World carriers per window", Float) = 0
        _LifeBase ("World carrier base lifetime", Float) = 0
        _BeamLength ("World beam length (metres)", Float) = 1
        [Toggle] _NoWrapJoin ("Rope . do not join across the loop seam", Float) = 0
        _UpLen ("Frame size", Float) = 1
        _SimRate ("Step rate (0 = smooth, SFM = 24)", Float) = 0
        [Enum(Screen,0,Screen Z axis,1,World plane,2,Particle normal,3)] _Orientation ("orientation_type", Float) = 0
        [Toggle] _Trail ("Sprite trail (render_sprite_trail)", Float) = 0
        _AlphaTrailFade ("$alphatrailfade", Float) = 1
        _RadiusTrailFade ("$radiustrailfade", Float) = 1

        [Header(Source material)]
        [NoScaleOffset] _MainTex ("$basetexture", 2D) = "white" {}
        [NoScaleOffset] _BaseTexture2 ("$basetexture2", 2D) = "black" {}
        [NoScaleOffset] _RampTexture ("$ramptexture", 2D) = "white" {}
        [Toggle] _UseRamp ("Use $ramptexture", Float) = 0
        [Enum(Normal,0,Rotate 90,1,Rotate 180,2,Rotate 270,3)] _TextureRotation ("Texture Orientation", Float) = 0
        _Color ("Tint (Unity extra)", Color) = (1,1,1,1)
        _OverbrightFactor ("$overbrightfactor", Float) = 1
        _AddSelf ("$addself", Float) = 0
        [Toggle] _AddSelfAccurate ("$addself: Source-accurate", Float) = 0
        _AddBaseTexture2 ("$addbasetexture2", Float) = 0
        [Toggle] _ExtractGreenAlpha ("$extractgreenalpha", Float) = 0
        [Toggle] _Mod2x ("$mod2x", Float) = 0
        [Toggle] _AllowHDR ("Allow HDR (off = clamp like Source)", Float) = 0
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        [Toggle] _MaxLumFrameBlend1 ("$maxlumframeblend1", Float) = 0
        [Toggle(_DUALSEQUENCE)] _DualSequence ("$dualsequence", Float) = 0
        [Enum(Average,0,AlphaFromFirst,1,FirstOverSecond,2)] _SequenceBlendMode ("$sequence_blend_mode", Float) = 0
        [Toggle] _MaxLumFrameBlend2 ("$maxlumframeblend2", Float) = 0
        _ZoomAnimateSeq2 ("$zoomanimateseq2", Float) = 1
        _DualTexel ("Second sequence texel (written by the converter)", Float) = 0
        [Toggle(_DEPTHBLEND)] _DepthBlend ("$depthblend", Float) = 0
        _DepthBlendScale ("$depthblendscale (Source units)", Float) = 50
        [Toggle] _InverseDepthBlend ("$inversedepthblend", Float) = 0
        _MinSize ("$minsize (screen fraction)", Float) = 0
        _MaxSize ("$maxsize (screen fraction)", Float) = 20
        _StartFadeSize ("$startfadesize", Float) = 10
        _EndFadeSize ("$endfadesize", Float) = 20
        _MaxDistance ("$maxdistance (Source units)", Float) = 100000
        _FarFadeInterval ("$farfadeinterval (Source units)", Float) = 400
        [Toggle] _NoFog ("$nofog", Float) = 0
        _SourceUnitScale ("Unity metres per Source unit", Float) = 0.01
        [Enum(Translucent,0,Additive,1,AddOverBlend,2,Premultiplied,3,Mod2x,4,Opaque,5)] _BlendMode ("Source Blend Mode", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        [Enum(Off,0,On,1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Hidden" "DisableBatching"="True" "PreviewType"="Plane" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local _DEPTHBLEND
            #pragma shader_feature_local _DUALSEQUENCE
            #include "SourceBakedTimelineSpritesGeom.cginc"

            half4 frag(g2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 color = SpriteCardColor(i.uv, i.blend, i.uv2, i.blend2, i.color, i.screenPos);
                if (_Mod2x > 0.5)
                {
                    if (_NoFog < 0.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0.5, 0.5, 0.5, 0.5)); }
                    return color;
                }
                if (_NoFog < 0.5)
                {
                    if (_BlendMode > 0.5 && _BlendMode < 3.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0, 0, 0, 0)); }
                    else { UNITY_APPLY_FOG(i.fogCoord, color); }
                }
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceBakedTimelineShaderGUI"
}
