// Source refract particles (heat haze, shockwave ripples) replayed from a baked Source simulation: the recorded
// particles distort what is behind them with the material's normal map, scaled by particle alpha, like
// Source/SpriteCardRefract. Uses a named GrabPass (allowed on VRChat PC). Script-free.
Shader "Source/Baked Timeline Refract"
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
        [NoScaleOffset] _NormalMap ("$normalmap / $bumpmap", 2D) = "gray" {}
        [Enum(Normal,0,Rotate 90,1,Rotate 180,2,Rotate 270,3)] _TextureRotation ("Texture Orientation", Float) = 0
        _RefractAmount ("$refractamount", Float) = 0.05
        _RefractTint ("$refracttint", Color) = (1,1,1,1)
        _RefractStrength ("Distortion strength multiplier (Unity)", Float) = 1
        _RefractMaxOffset ("Max distortion (fraction of screen)", Range(0.01, 1)) = 0.2
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        _MinSize ("$minsize (screen fraction)", Float) = 0
        _MaxSize ("$maxsize (screen fraction)", Float) = 20
        _MaxDistance ("$maxdistance (Source units)", Float) = 100000
        _FarFadeInterval ("$farfadeinterval (Source units)", Float) = 400
        _SourceUnitScale ("Unity metres per Source unit", Float) = 0.01
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
    }

    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Hidden" "DisableBatching"="True" "PreviewType"="Plane" }
        GrabPass { "_SourceRefractGrab" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "SourceBakedTimelineSpritesGeom.cginc"

            sampler2D _NormalMap;
            sampler2D _SourceRefractGrab;
            float _RefractAmount, _RefractStrength, _RefractMaxOffset;
            fixed4 _RefractTint;

            half4 frag(g2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float b = _BlendFrames > 0.5 ? i.blend : 0.0;
                float4 n = lerp(tex2D(_NormalMap, i.uv.xy), tex2D(_NormalMap, i.uv.zw), b);
                // Source refract normal maps keep a mask in alpha (0 = no distortion)
                float2 normalXY = n.rg * 2.0 - 1.0;
                float2 offset = normalXY * n.a * _RefractAmount * _RefractStrength * i.color.a;
                float len = length(offset);
                if (len > _RefractMaxOffset) offset *= _RefractMaxOffset / len;
                float2 uv = i.grabPos.xy / max(i.grabPos.w, 1e-5) + offset;
                half4 scene = tex2D(_SourceRefractGrab, uv);
                half3 tint = _RefractTint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                tint = GammaToLinearSpace(tint);
                #endif
                scene.rgb *= lerp(half3(1, 1, 1), tint, i.color.a);
                return half4(scene.rgb, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceBakedTimelineShaderGUI"
}
