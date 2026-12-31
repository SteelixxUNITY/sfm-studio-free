Shader "Source/SourceGeneric"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Texture", 2D) = "white" {}
        [MainColor] [HDR] _Color ("Base Tint", Color) = (1,1,1,1)
        _Color2 ("VMT Color 2 Tint", Color) = (1,1,1,1)
        _BaseDistortionMap ("Base UV Distortion Map", 2D) = "gray" {}
        _BaseDistortionStrength ("Base UV Distortion Strength", Range(0,0.25)) = 0
        _BaseDistortionScrollVector ("Base UV Distortion Scroll Speed", Vector) = (0,0,0,0)
        _BlendTintByBaseAlphaEnabled ("Blend Color 2 by Base Alpha", Float) = 0
        [Header(Texture Motion and Flipbook Animation)]
        [HideInInspector] _FlipbookEnabled ("Enable Flipbook Animation", Float) = 0
        [HideInInspector] _AnimationSpeed ("Flipbook Playback Speed", Float) = 1
        _BaseScrollVector ("Base Texture Scroll XY", Vector) = (0,0,0,0)
        _DetailScrollVector ("Detail Texture Scroll XY", Vector) = (0,0,0,0)
        _BumpScrollVector ("Normal Texture Scroll XY", Vector) = (0,0,0,0)
        _DetailNormalScrollVector ("Second Normal Scroll XY", Vector) = (0,0,0,0)
        _BaseAnimation ("Base Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _BumpAnimation ("Normal Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _DetailNormalAnimation ("Second Normal Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _DetailAnimation ("Detail Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _SelfIllumAnimation ("Self Illumination Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _EmissiveBlendAnimation ("Emissive Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0,5)) = 1
        _DetailTex ("Detail Texture", 2D) = "gray" {}
        _DetailScale ("Detail Tiling", Float) = 1
        _DetailBlendFactor ("Detail Blend", Range(0,10)) = 1
        [Enum(Modulate2X,0,Add,1,DetailOverBase,2,Fade,3,BaseOverDetail,4,AddSelfIllum,5,Multiply,8)] _DetailBlendMode ("Detail Blend Mode", Float) = 0
        _DetailNormalMap ("Detail Normal", 2D) = "bump" {}
        _DetailNormalScale ("Detail Normal Strength", Range(0,5)) = 1
        _LightWarpTexture ("Light Warp Ramp", 2D) = "white" {}
        _EnvMapMask ("Environment Mask", 2D) = "white" {}
        _EnvCube ("Environment Cubemap ($envmap)", Cube) = "" {}
        [HideInInspector] _HasEnvCube ("Has Environment Cubemap", Float) = 0
        [ToggleUI] _EnvFollowScene ("Cubemap Dims With Scene Reflections", Float) = 1
        [HideInInspector] _DetailTexIsLinear ("Detail Texture Imported Linear (decode as sRGB)", Float) = 0
        [HideInInspector] _EmissiveBlendBaseIsLinear ("Emissive Base Imported Linear (decode as sRGB)", Float) = 0
        [HideInInspector] _SelfIllumTintRaw ("Source $selfillumtint (raw, w = set)", Vector) = (0,0,0,0)
        [HideInInspector] _SFMPremultiplied ("Premultiplied Translucency", Float) = 0
        [HideInInspector] _SourceSkinPath ("Source Skin Shader Path", Float) = 0
        _EnvMapTint ("Environment Tint", Color) = (1,1,1,1)
        _EnvMapFresnel ("Environment Fresnel", Range(0,1)) = 0
        _EnvMapContrast ("Environment Contrast ($envmapcontrast)", Range(0,1)) = 0
        _EnvMapSaturation ("Environment Saturation ($envmapsaturation)", Range(0,1)) = 1
        _NormalMapAlphaEnvMapMaskEnabled ("Use Normal Alpha for Environment Mask", Float) = 0
        _SelfIllumMask ("Self Illumination Mask", 2D) = "white" {}
        [HDR] _SelfIllumTint ("Self Illumination Tint", Color) = (1,1,1,1)
        _SelfIllumStrength ("Self Illumination Brightness", Range(0,10)) = 1
        [HDR] _EmissiveBlendTint ("Emissive Blend Tint", Color) = (1,1,1,1)
        _EmissiveBlendTex ("Emissive Blend Texture", 2D) = "black" {}
        _EmissiveBlendBaseTex ("Emissive Blend Mask", 2D) = "white" {}
        _EmissiveBlendFlowTex ("Emissive Blend Flow Map", 2D) = "gray" {}
        _EmissiveBlendStrength ("Emissive Blend Strength", Range(0,1)) = 1
        _EmissiveBlendScrollVector ("Emissive Blend Scroll Speed", Vector) = (0.11,0.124,0,0)
        _EmissiveBlendTextureScrollVector ("Emissive Texture Transform Scroll XY", Vector) = (0,0,0,0)
        _EmissiveBlendFlowDistortion ("Emissive Flow UV Distortion", Range(0,5)) = 0.5
        _EmissiveBlendFlicker ("Emissive Blend Flicker", Range(0,1)) = 0
        [Toggle] _EmissiveBlendSourceFlow ("Flow Map Is UV (Source)", Float) = 1
        _PhongTint ("Phong Tint", Color) = (1,1,1,1)
        _PhongBoost ("Phong Boost", Range(0,8)) = 1
        _PhongExponent ("Phong Exponent", Range(1,256)) = 24
        _PhongExponentTexture ("Phong Exponent Texture", 2D) = "white" {}
        _PhongWarpTexture ("Phong Warp Lookup", 2D) = "white" {}
        _PhongFresnelRanges ("Phong Fresnel Min / Max / Exponent", Vector) = (0.5,1,5,0)
        _PhongDisableHalfLambert ("Disable Half-Lambert for Phong", Float) = 0
        _RimLightExponent ("Rim Exponent", Range(0.1,64)) = 4
        _RimLightBoost ("Rim Boost", Range(0,8)) = 1
        _AmbientLift ("Source Ambient Fill", Range(0,1)) = 0.12
        _LightingNeutrality ("Neutralize Colored Scene Lighting", Range(0,1)) = 0.85
        _SFMShading ("SFM Accurate Shading (VertexLitGeneric rules)", Float) = 0
        _PhongMaskTex ("Phong Mask (from normal-map alpha)", 2D) = "white" {}
        [HideInInspector] _HasPhongMaskTex ("Has Phong Mask Texture", Float) = 0
        [HideInInspector] _BaseMapAlphaPhongMask ("Phong Mask From Base Alpha", Float) = 0
        [HideInInspector] _InvertPhongMask ("Invert Phong Mask", Float) = 0
        [HideInInspector] _PhongExponentFromTexture ("Exponent From Texture Red", Float) = 0
        [HideInInspector] _RimMask ("Rim Mask From Exponent Alpha", Float) = 0
        [HideInInspector] _BaseAlphaEnvMapMask ("Envmap Mask From Base Alpha", Float) = 0
        [HideInInspector] _SFMFogReceive ("Receive SFM Fog When Transparent", Float) = 1
        [HideInInspector] _SFMStencil ("SFM Fog / AO Exclusion (0 = none, 32 = no fog, 96 = no fog or AO, +128 = SFM darkens it with AO)", Float) = 0
        [HideInInspector] _SFMGlowIgnoresFX ("Glow Ignores SFM Fog / AO", Float) = 1
        _Cutoff ("Alpha Test Reference", Range(0,1)) = 0.5
        [Enum(Opaque,0,AlphaTest,1,Translucent,2,Additive,3)] _Mode ("Blend Mode", Float) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _EnvMapEnabled ("Environment Map Enabled", Float) = 0
        [HideInInspector] _HasEnvMapMask ("Has Environment Mask", Float) = 0
        [HideInInspector] _HasSelfIllumMask ("Has Self Illumination Mask", Float) = 0
        [HideInInspector] _EmissiveBlendEnabled ("Emissive Blend Enabled", Float) = 0
        [HideInInspector] _HasDetailNormal ("Has Detail Normal", Float) = 0
        [HideInInspector] _HasLightWarpTexture ("Has Light Warp Texture", Float) = 0
        [HideInInspector] _HasPhongExponentTexture ("Has Phong Exponent Texture", Float) = 0
        [HideInInspector] _HasPhongWarpTexture ("Has Phong Warp Texture", Float) = 0
        [HideInInspector] _SelfIllum ("Self Illumination", Float) = 0
        [HideInInspector] _BaseDistortionEnabled ("Enable Base UV Distortion", Float) = 0
        [HideInInspector] _Phong ("Phong Enabled", Float) = 0
        [HideInInspector] _PhongAlbedoTint ("Phong Albedo Tint", Float) = 0
        [HideInInspector] _HalfLambert ("Half Lambert", Float) = 0
        [HideInInspector] _VertexColor ("Use Vertex Color", Float) = 0
        // Set per renderer (SourceBspAmbientReceiver) on a map's static props: the vertex colour holds VRAD's baked
        // per-vertex lighting (sp_hdr_N.vhv), used as the prop's whole diffuse light like Source's vertex-lit props.
        [HideInInspector] _SourceStaticLighting ("Static Prop Baked Lighting", Float) = 0
        // Set per renderer (SourceBspAmbientReceiver): the map's ambient cube where the model stands, evaluated like
        // Source (sum of n_i^2 * cube side), replacing Unity's flat scene ambient. Order: Source +X -X +Y -Y +Z -Z.
        [HideInInspector] _SourceAmbientCube ("Map Ambient Cube", Float) = 0
        [HideInInspector] _SourceAmbientPX ("Ambient +X", Vector) = (0,0,0,0)
        [HideInInspector] _SourceAmbientNX ("Ambient -X", Vector) = (0,0,0,0)
        [HideInInspector] _SourceAmbientPY ("Ambient +Y", Vector) = (0,0,0,0)
        [HideInInspector] _SourceAmbientNY ("Ambient -Y", Vector) = (0,0,0,0)
        [HideInInspector] _SourceAmbientPZ ("Ambient +Z", Vector) = (0,0,0,0)
        [HideInInspector] _SourceAmbientNZ ("Ambient -Z", Vector) = (0,0,0,0)
        [HideInInspector] _VertexAlpha ("Use Vertex Alpha", Float) = 0
        [HideInInspector] _RimLight ("Rim Light Enabled", Float) = 0
        [HideInInspector] _SourceTextureRotation ("Base Texture Rotation", Float) = 0
        [HideInInspector] _BaseFlipbookBlend ("Blend Base Flipbook Frames", Float) = 1
        [HideInInspector] _BaseTextureWhite ("Force Base Texture RGB White", Float) = 0
        [HideInInspector] _BaseAnimationPlayback ("Base Animation Playback", Float) = 0
        [HideInInspector] _BaseAnimationStartFrame ("Base Animation Start Frame", Float) = 0
        [HideInInspector] _BumpMapRotation ("Normal Texture Rotation", Float) = 0
        [HideInInspector] _DetailTexRotation ("Detail Texture Rotation", Float) = 0
        [HideInInspector] _DetailNormalMapRotation ("Detail Normal Rotation", Float) = 0
        [HideInInspector] _EnvMapMaskRotation ("Environment Mask Rotation", Float) = 0
        [HideInInspector] _SelfIllumMaskRotation ("Self Illumination Rotation", Float) = 0
        [HideInInspector] _EmissiveBlendTexRotation ("Emissive Blend Texture Rotation", Float) = 0
        [HideInInspector] _EmissiveBlendBaseTexRotation ("Emissive Blend Mask Rotation", Float) = 0
        [HideInInspector] _EmissiveBlendFlowTexRotation ("Emissive Blend Flow Rotation", Float) = 0
        [HideInInspector] _PhongExponentTextureRotation ("Phong Exponent Rotation", Float) = 0
        [HideInInspector] [NoScaleOffset] _ProxyTex ("VMT Animation Table", 2D) = "black" {}
        [HideInInspector] _ProxyOn ("Play VMT Animation", Float) = 0
        [HideInInspector] _ProxyPeriod ("VMT Animation Length (s)", Float) = 1
        [HideInInspector] _ProxySpeed ("VMT Animation Speed", Float) = 1
        [HideInInspector] _ProxyUseA ("VMT Animation: Transforms", Vector) = (0,0,0,0)
        [HideInInspector] _ProxyUseB ("VMT Animation: Colors", Vector) = (0,0,0,0)
        [HideInInspector] _ProxyUseC ("VMT Animation: Glow, Frames, Refraction", Vector) = (0,0,0,0)
        [HideInInspector] _MasksFollowBase ("Glow And Exponent Masks Use The Base Texture's UV", Float) = 0
        [HideInInspector] _SelfIllumFresnel ("$selfillumfresnel (scale, bias, exponent, max; 0 = off)", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="VertexLit" }
        LOD 250
        Cull [_Cull]
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        // Lets a material opt out of the SFM Fog (bit 32) or the SFM Fog and AO (bits 32 + 64) quads. Bit 128 marks
        // materials that get ambient occlusion in SFM itself (shiny models), for the AO setting "Only where SFM has it".
        Stencil
        {
            Ref [_SFMStencil]
            WriteMask 224
            Comp Always
            Pass Replace
        }

        CGPROGRAM
        #pragma target 3.0
        #pragma surface SourceSurf SourcePhong fullforwardshadows addshadow keepalpha nofog vertex:SourceVertex finalcolor:SourceFinalColor exclude_path:deferred exclude_path:prepass nodynlightmap nolppv
        // VRChat and SFM Studio draw forward only: no deferred / realtime-GI / LPPV variants (smaller builds, faster uploads).
        #pragma multi_compile_fog
        #pragma multi_compile_instancing

        #include "UnityCG.cginc"
        #include "UnityStandardUtils.cginc"
        #include "UnityPBSLighting.cginc"
        #include "SFMFog.cginc"
        #include "SfmLights.cginc"
        #include "SourceProxies.cginc"

        // 1 while the current forward-add pass draws an imported SFM session light (set in LightingSourcePhong).
        static half SourceSfmLightActive = 0.0;

        // Source materials can bind many optional textures at once. Give the
        // common base texture the only custom sampler and share its state for
        // the remaining textures so DX11 stays below its 16-sampler limit.
        // On APIs that combine textures and samplers, Unity's macros retain
        // the normal per-texture sampling behavior.
        UNITY_DECLARE_TEX2D(_MainTex);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_BaseDistortionMap);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_BumpMap);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_DetailTex);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_DetailNormalMap);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_LightWarpTexture);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_EnvMapMask);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_SelfIllumMask);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_EmissiveBlendTex);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_EmissiveBlendBaseTex);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_EmissiveBlendFlowTex);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_PhongExponentTexture);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_PhongWarpTexture);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_PhongMaskTex);
        // The material's own $envmap cubemap borrows the reflection probe's sampler (no extra sampler slot).
        UNITY_DECLARE_TEXCUBE_NOSAMPLER(_EnvCube);
        half _HasEnvCube;
        half _EnvFollowScene;
        half _DetailTexIsLinear;
        half _EmissiveBlendBaseIsLinear;
        float4 _SelfIllumTintRaw;
        half _SFMPremultiplied;
        half _SourceSkinPath;
        half _SrcBlend;

        float4 _MainTex_TexelSize;
        float4 _MainTex_ST;
        float4 _BaseDistortionMap_ST;
        float4 _BumpMap_ST;
        float4 _DetailTex_ST;
        float4 _DetailNormalMap_ST;
        float4 _EnvMapMask_ST;
        float4 _SelfIllumMask_ST;
        float4 _BumpMap_TexelSize;
        float4 _DetailTex_TexelSize;
        float4 _DetailNormalMap_TexelSize;
        float4 _SelfIllumMask_TexelSize;
        float4 _EmissiveBlendTex_TexelSize;
        float4 _LightWarpTexture_TexelSize;
        float4 _PhongWarpTexture_TexelSize;
        float4 _EmissiveBlendTex_ST;
        float4 _EmissiveBlendBaseTex_ST;
        float4 _EmissiveBlendFlowTex_ST;
        half4 _Color;
        fixed4 _Color2;
        fixed4 _EnvMapTint;
        half4 _SelfIllumTint;
        half4 _EmissiveBlendTint;
        fixed4 _PhongTint;
        half4 _EmissiveBlendScrollVector;
        half4 _EmissiveBlendTextureScrollVector;
        half4 _PhongFresnelRanges;
        half4 _BaseAnimation;
        half4 _BumpAnimation;
        half4 _DetailNormalAnimation;
        half4 _DetailAnimation;
        half4 _SelfIllumAnimation;
        half4 _EmissiveBlendAnimation;
        half _BaseFlipbookBlend;
        half _BaseTextureWhite;
        half _BaseAnimationPlayback;
        half _BaseAnimationStartFrame;
        half _AnimationSpeed;
        half _FlipbookEnabled;
        half _BaseDistortionEnabled;
        half _BaseDistortionStrength;
        half4 _BaseDistortionScrollVector;
        half4 _BaseScrollVector;
        half4 _DetailScrollVector;
        half4 _BumpScrollVector;
        half4 _DetailNormalScrollVector;
        half _BumpScale;
        half _DetailScale;
        half _DetailBlendFactor;
        half _DetailBlendMode;
        half _DetailNormalScale;
        half _PhongBoost;
        half _PhongExponent;
        half _Cutoff;
        half _Mode;
        half _EnvMapEnabled;
        half _HasEnvMapMask;
        half _NormalMapAlphaEnvMapMaskEnabled;
        half _HasSelfIllumMask;
        half _HasDetailNormal;
        half _HasLightWarpTexture;
        half _HasPhongExponentTexture;
        half _HasPhongWarpTexture;
        half _SelfIllum;
        half _SelfIllumStrength;
        half _EmissiveBlendEnabled;
        half _EmissiveBlendStrength;
        half _EmissiveBlendFlowDistortion;
        half _EmissiveBlendFlicker;
        half _EmissiveBlendSourceFlow;
        half _Phong;
        half _PhongAlbedoTint;
        half _PhongDisableHalfLambert;
        half _HalfLambert;
        half _BlendTintByBaseAlphaEnabled;
        half _EnvMapFresnel;
        half _EnvMapContrast;
        half _EnvMapSaturation;
        half _VertexColor;
        half _SourceStaticLighting;
        half _SourceAmbientCube;
        float4 _SourceBspWorldGrade; // global, Map Lighting: lightmap brightness / tint (w = 0: unused)
        float4 _SourceAmbientPX, _SourceAmbientNX, _SourceAmbientPY, _SourceAmbientNY, _SourceAmbientPZ, _SourceAmbientNZ;

        // Source's ambient cube shading for a Unity world normal (Unity (x, y, z) = Source (-y, z, x)).
        half3 SourceAmbientCubeAt(half3 unityNormal)
        {
            half3 n = half3(unityNormal.z, -unityNormal.x, unityNormal.y);
            half3 sq = n * n;
            return sq.x * (n.x >= 0 ? _SourceAmbientPX.rgb : _SourceAmbientNX.rgb)
                 + sq.y * (n.y >= 0 ? _SourceAmbientPY.rgb : _SourceAmbientNY.rgb)
                 + sq.z * (n.z >= 0 ? _SourceAmbientPZ.rgb : _SourceAmbientNZ.rgb);
        }
        half _VertexAlpha;
        half _RimLight;
        half _RimLightExponent;
        half _RimLightBoost;
        half _AmbientLift;
        half _LightingNeutrality;
        half _SourceTextureRotation;
        half _BumpMapRotation;
        half _DetailTexRotation;
        half _DetailNormalMapRotation;
        half _EnvMapMaskRotation;
        half _SelfIllumMaskRotation;
        half _EmissiveBlendTexRotation;
        half _EmissiveBlendBaseTexRotation;
        half _EmissiveBlendFlowTexRotation;
        half _PhongExponentTextureRotation;
        half _SFMShading;
        half _HasPhongMaskTex;
        half _BaseMapAlphaPhongMask;
        half _InvertPhongMask;
        half _PhongExponentFromTexture;
        half _RimMask;
        half _BaseAlphaEnvMapMask;
        half _SFMFogReceive;
        half _SFMStencil;
        half _SFMGlowIgnoresFX;
        half _MasksFollowBase;
        half4 _SelfIllumFresnel;

        // The settings VMT animation can change, as they are right now (SourceProxyBegin; the lighting reads them too).
        static half4 NowColor, NowIllum;
        static half3 NowColor2, NowEnvTint, NowEmissive;
        static half NowDetailBlend, NowPhongBoost;
        static float4 NowFrames;
        void SourceProxyBegin()
        {
            NowColor = _Color; NowColor2 = _Color2.rgb; NowDetailBlend = _DetailBlendFactor;
            NowEnvTint = _EnvMapTint.rgb; NowPhongBoost = _PhongBoost; NowIllum = 0.0;
            NowEmissive = _EmissiveBlendTint.rgb * _EmissiveBlendStrength;
            NowFrames = -1.0;
            if (_ProxyOn < 0.5) return;
            if (_ProxyUseB.x > 0.5) NowColor = SourceProxyRow(8);
            if (_ProxyUseB.y > 0.5) { half4 row = SourceProxyRow(9); NowColor2 = row.rgb; NowDetailBlend = _DetailBlendFactor > 0.0 ? row.a : 0.0; }
            if (_ProxyUseB.z > 0.5) NowIllum = half4(SourceProxyRow(10).rgb, 1.0);
            if (_ProxyUseB.w > 0.5) { half4 row = SourceProxyRow(11); NowEnvTint = row.rgb; NowPhongBoost = row.a; }
            if (_ProxyUseC.x > 0.5) { half4 row = SourceProxyRow(12); NowEmissive = row.rgb * row.a; }
            if (_ProxyUseC.y > 0.5) NowFrames = SourceProxyFrames();
        }

        struct Input
        {
            float2 sourceUv;
            float4 color : COLOR;
            float3 worldPos;
            float3 worldNormal; INTERNAL_DATA
            fixed facing : VFACE;
        };

        // SurfaceOutput plus the extra per-pixel masks the SFM-accurate lighting path needs.
        struct SourceSurfaceOutput
        {
            fixed3 Albedo;
            fixed3 Normal;
            fixed3 Emission;
            half Specular;
            fixed Gloss;
            fixed Alpha;
            half4 SfmData;      // x = phong mask, y = rim mask, z = albedo tint amount, w = self-illum mask (max)
            half SfmExponent;   // Source phong exponent
            half3 SfmSpecTint;  // Source specular tint: $phongtint, or the albedo tint from the exponent map
            half3 SfmSelfIllum; // Source self-illum mask per channel (0..1)
            float3 SfmWorldPos; // for the exact falloff of imported SFM lights
            half3 SfmBaked;     // map static prop: baked vertex lighting (linear), when _SourceStaticLighting is on
        };

        // Premultiplied only while the material really blends with One (other tools may reset it).
        bool SourcePremultiplied()
        {
            return _SFMPremultiplied > 0.5 && _Mode > 1.5 && _SrcBlend < 1.5;
        }

        void SourceVertex(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.sourceUv = v.texcoord.xy;
        }

        float2 SourceTextureUv(float2 rawUv, float4 textureTransform)
        {
            return rawUv * textureTransform.xy + textureTransform.zw;
        }

        float2 SourceRotateUv(float2 uv, half degrees)
        {
            float sineValue, cosineValue;
            sincos(radians(degrees), sineValue, cosineValue);
            uv -= 0.5;
            uv = float2(cosineValue * uv.x - sineValue * uv.y,
                        sineValue * uv.x + cosineValue * uv.y);
            return uv + 0.5;
        }

        float2 SourceFlipbookUvForFrame(float2 uv, float frame, float frameCount,
            float columns, float rows, float2 texelSize)
        {
            uv = frac(uv);
            frame = fmod(frame, frameCount);
            float2 tileSize = float2(1.0 / columns, 1.0 / rows);
            float2 tile = float2(fmod(frame, columns), floor(frame / columns));
            float2 inset = min(texelSize * 0.5, tileSize * 0.49);
            return tile * tileSize + clamp(uv * tileSize, inset, tileSize - inset);
        }

        // stillFrame: the frame VMT animation picked, or -1 to play at the texture's own speed.
        float2 SourceFlipbookUv(float2 uv, half4 animation, float2 texelSize, float stillFrame)
        {
            if (_FlipbookEnabled <= 0.5)
                return uv;
            float frameCount = max(1.0, floor(animation.x + 0.5));
            float columns = max(1.0, floor(animation.y + 0.5));
            float rows = max(1.0, floor(animation.z + 0.5));
            if (frameCount <= 1.0)
                return uv;

            float frame = stillFrame >= 0.0 ? stillFrame : floor(_Time.y * max(animation.w, 0.0) * max(_AnimationSpeed, 0.0));
            return SourceFlipbookUvForFrame(uv, frame, frameCount, columns, rows, texelSize);
        }

        float SourceBaseFlipbookFrame(float frameStep, float frameCount, half playbackMode, half startFrame)
        {
            float firstFrame = fmod(floor(startFrame + 0.5), frameCount);
            if (playbackMode < 0.5)
                return fmod(firstFrame + frameStep, frameCount);

            if (playbackMode < 1.5)
            {
                float period = max(1.0, frameCount * 2.0 - 2.0);
                float sequenceFrame = fmod(firstFrame + frameStep, period);
                return sequenceFrame < frameCount ? sequenceFrame : period - sequenceFrame;
            }

            return min(firstFrame + frameStep, frameCount - 1.0);
        }

        void SourceFlipbookUvPair(float2 uv, half4 animation, float2 texelSize,
            half playbackMode, half startFrame, out float2 currentUv, out float2 nextUv, out half blend)
        {
            if (_FlipbookEnabled <= 0.5)
            {
                currentUv = uv;
                nextUv = uv;
                blend = 0.0;
                return;
            }
            float frameCount = max(1.0, floor(animation.x + 0.5));
            float columns = max(1.0, floor(animation.y + 0.5));
            float rows = max(1.0, floor(animation.z + 0.5));
            if (frameCount <= 1.0)
            {
                currentUv = uv;
                nextUv = uv;
                blend = 0.0;
                return;
            }

            float framePosition = max(0.0, _Time.y * max(animation.w, 0.0) * max(_AnimationSpeed, 0.0));
            float currentStep = floor(framePosition);
            float currentFrame = SourceBaseFlipbookFrame(currentStep, frameCount, playbackMode, startFrame);
            float nextFrame = SourceBaseFlipbookFrame(currentStep + 1.0, frameCount, playbackMode, startFrame);
            blend = animation.w > 0.0 && _AnimationSpeed > 0.0 ? frac(framePosition) : 0.0;
            if (NowFrames.x >= 0.0) { currentFrame = nextFrame = NowFrames.x; blend = 0.0; }
            currentUv = SourceFlipbookUvForFrame(uv, currentFrame, frameCount,
                columns, rows, texelSize);
            nextUv = SourceFlipbookUvForFrame(uv, nextFrame, frameCount,
                columns, rows, texelSize);
        }

        void SourceSurf(Input IN, inout SourceSurfaceOutput o)
        {
            SourceProxyBegin();
            float2 baseSourceUv = SourceTextureUv(IN.sourceUv, _MainTex_ST);
            if (_BaseDistortionEnabled > 0.5 && _BaseDistortionStrength > 0.0)
            {
                float2 distortionUv = SourceTextureUv(baseSourceUv, _BaseDistortionMap_ST) +
                    _BaseDistortionScrollVector.xy * _Time.y;
                half2 distortion = UNITY_SAMPLE_TEX2D_SAMPLER(_BaseDistortionMap, _MainTex, distortionUv).rg * 2.0 - 1.0;
                baseSourceUv += distortion * _BaseDistortionStrength;
            }
            float2 baseUv = _ProxyOn > 0.5 && _ProxyUseA.x > 0.5
                ? SourceProxyUv(IN.sourceUv, 0)
                : SourceRotateUv(baseSourceUv, _SourceTextureRotation) + _BaseScrollVector.xy * _Time.y;
            float2 baseFrameUv, nextBaseFrameUv;
            half baseFrameBlend;
            SourceFlipbookUvPair(baseUv, _BaseAnimation, _MainTex_TexelSize.xy,
                _BaseAnimationPlayback, _BaseAnimationStartFrame,
                baseFrameUv, nextBaseFrameUv, baseFrameBlend);
            fixed4 baseSample = UNITY_SAMPLE_TEX2D(_MainTex, baseFrameUv);
            if (_BaseFlipbookBlend > 0.5 && baseFrameBlend > 0.0)
                baseSample = lerp(baseSample, UNITY_SAMPLE_TEX2D(_MainTex, nextBaseFrameUv), baseFrameBlend);
            if (_BaseTextureWhite > 0.5)
                baseSample.rgb = 1.0;
            // Source order (skin / vertexlit shaders): TextureCombine (detail) on the raw base texture,
            // then the albedo is multiplied by $color * $color2. With $blendtintbybasealpha the $color2
            // part only applies where the base alpha marks it (e.g. tinted metal panels).
            half4 combined = baseSample;
            float2 detailUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _DetailTex_ST), _DetailTexRotation) * _DetailScale +
                _DetailScrollVector.xy * _Time.y;
            if (_ProxyOn > 0.5 && _ProxyUseA.z > 0.5) detailUv = SourceProxyUv(IN.sourceUv, 4);
            detailUv = SourceFlipbookUv(detailUv, _DetailAnimation, _DetailTex_TexelSize.xy, NowFrames.z);
            half4 detailSample = UNITY_SAMPLE_TEX2D_SAMPLER(_DetailTex, _MainTex, detailUv);
            if (_DetailTexIsLinear > 0.5)
                detailSample.rgb = GammaToLinearSpace(detailSample.rgb); // Source reads non-mod2x detail as sRGB
            // $detailblendfactor is NOT clamped in Source: mod2x with a factor of 2 or 5 deliberately
            // exaggerates the detail (scratched / worn metal). Mode numbers are Source's TCOMBINE_*.
            half detailFactor = max(NowDetailBlend, 0.0);
            half3 detailGlow = 0.0;
            if (_DetailBlendMode < 0.5)
                combined.rgb *= lerp(1.0, detailSample.rgb * 2.0, detailFactor); // mod2x, read linear
            else if (_DetailBlendMode < 1.5)
                combined.rgb += detailSample.rgb * detailFactor;
            else if (_DetailBlendMode < 2.5)
                combined.rgb = lerp(combined.rgb, detailSample.rgb, saturate(detailSample.a * detailFactor));
            else if (_DetailBlendMode < 3.5)
                combined = lerp(combined, detailSample, saturate(detailFactor)); // fade (alpha too)
            else if (_DetailBlendMode < 4.5)
            {
                combined.rgb = lerp(combined.rgb, detailSample.rgb, saturate(detailFactor * (1.0 - baseSample.a)));
                combined.a = detailSample.a;
            }
            else if (_DetailBlendMode < 5.5)
                detailGlow = detailSample.rgb * detailFactor; // added after lighting, like self-illum
            else if (_DetailBlendMode < 6.5)
            {
                half thresholdMul = detailFactor >= 0.5 ? 1.0 / max(detailFactor, 1e-3) : 4.0 * detailFactor;
                half thresholdAdd = detailFactor >= 0.5 ? 1.0 - thresholdMul : -0.5 * thresholdMul;
                detailGlow = saturate(thresholdMul * detailSample.rgb + thresholdAdd);
            }
            else if (_DetailBlendMode < 7.5)
                combined.rgb *= lerp(1.0, 2.0 * lerp(detailSample.r, detailSample.a, combined.a), detailFactor); // mod2x, base alpha picks the pattern
            else if (_DetailBlendMode < 8.5)
                combined = lerp(combined, combined * detailSample, saturate(detailFactor)); // multiply (alpha too)
            else if (_DetailBlendMode < 9.5)
                combined.a = lerp(combined.a, combined.a * detailSample.a, saturate(detailFactor)); // mask base alpha
            // 10 / 11 (self-shadowed bump detail) do not apply to model shaders: no change

            half baseAlpha = combined.a; // Source reads every alpha-driven mask after TextureCombine
            half3 rawAlbedo = combined.rgb; // what Source's phong albedo tint uses (before $color)
            // skin_ps20b: with $blendtintbybasealpha the whole modulation ($color * $color2) is applied only
            // where the base alpha marks it; elsewhere the texture stays as it is.
            half4 baseColor = combined;
            half3 modulation = NowColor.rgb * NowColor2;
            if (_BlendTintByBaseAlphaEnabled > 0.5)
                baseColor.rgb = lerp(combined.rgb, combined.rgb * modulation, saturate(baseAlpha));
            else
                baseColor.rgb *= modulation;
            baseColor.a *= NowColor.a;
            baseColor.rgb *= lerp(1.0, IN.color.rgb, _SourceStaticLighting > 0.5 ? 0.0 : saturate(_VertexColor)); // baked prop light is not a tint
            baseColor.a *= lerp(1.0, IN.color.a, saturate(_VertexAlpha));

            if (_Mode > 0.5 && _Mode < 1.5)
                clip(baseColor.a - _Cutoff);
            #ifdef UNITY_PASS_SHADOWCASTER
            // Glass, glows and other see-through materials throw no shadow in Source.
            if (_Mode > 1.5) clip(-1);
            #endif

            o.Albedo = baseColor.rgb;
            o.Alpha = baseColor.a;
            float2 normalUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _BumpMap_ST), _BumpMapRotation) + _BumpScrollVector.xy * _Time.y;
            if (_ProxyOn > 0.5 && _ProxyUseA.y > 0.5) normalUv = SourceProxyUv(IN.sourceUv, 2);
            normalUv = SourceFlipbookUv(normalUv, _BumpAnimation, _BumpMap_TexelSize.xy, NowFrames.y);
            half4 normalSample = UNITY_SAMPLE_TEX2D_SAMPLER(_BumpMap, _MainTex, normalUv);
            o.Normal = UnpackScaleNormal(normalSample, _BumpScale);
            if (_HasDetailNormal > 0.5)
            {
                float2 detailNormalUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _DetailNormalMap_ST), _DetailNormalMapRotation) * _DetailScale +
                    _DetailNormalScrollVector.xy * _Time.y;
                detailNormalUv = SourceFlipbookUv(detailNormalUv, _DetailNormalAnimation, _DetailNormalMap_TexelSize.xy, -1.0);
                half3 detailNormal = UnpackScaleNormal(UNITY_SAMPLE_TEX2D_SAMPLER(_DetailNormalMap, _MainTex, detailNormalUv), _DetailNormalScale);
                o.Normal = BlendNormals(o.Normal, detailNormal);
            }

            // With Cull Off (or Front) the back of a polygon is visible too. Its surface faces the
            // other way, so flip the normal there; otherwise the back is lit as if it were the front.
            if (IN.facing < 0.0)
                o.Normal.z = -o.Normal.z;

            float2 selfIllumUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _SelfIllumMask_ST), _SelfIllumMaskRotation);
            if (_MasksFollowBase > 0.5) selfIllumUv = baseUv;
            selfIllumUv = SourceFlipbookUv(selfIllumUv, _SelfIllumAnimation, _SelfIllumMask_TexelSize.xy, -1.0);
            // Source: the self-illum mask is RGB (or base alpha without a mask texture), read linear.
            half3 illumMask3 = _HasSelfIllumMask > 0.5
                ? UNITY_SAMPLE_TEX2D_SAMPLER(_SelfIllumMask, _MainTex, selfIllumUv).rgb
                : baseAlpha.xxx;
            half illumMask = max(illumMask3.r, max(illumMask3.g, illumMask3.b));
            // SFM mode blends self-illumination in the lighting function (Source replaces the lit
            // colour instead of adding to it), so only the legacy path writes it to Emission.
            o.Emission = _SFMShading > 0.5
                ? fixed3(0.0, 0.0, 0.0)
                : baseColor.rgb * _SelfIllumTint.rgb * illumMask3 * _SelfIllum * _SelfIllumStrength;
            o.Emission += detailGlow;
            // Premultiplied translucency: main-pass light is faded by alpha; the emissive blend below is
            // Source's separate ONE/ONE pass and is not.
            if (SourcePremultiplied())
                o.Emission *= baseColor.a;

            if (_EmissiveBlendEnabled > 0.5)
            {
                float timeValue = _Time.y;
                float2 scroll = (_EmissiveBlendScrollVector.xy + _EmissiveBlendTextureScrollVector.xy) * timeValue;
                // Source's emissive pass reads the flow map and mask at the raw mesh UV (no base transform).
                float2 flowUv = IN.sourceUv * _EmissiveBlendFlowTex_ST.xy + _EmissiveBlendFlowTex_ST.zw;
                half2 flowVector = UNITY_SAMPLE_TEX2D_SAMPLER(_EmissiveBlendFlowTex, _MainTex,
                    frac(SourceRotateUv(flowUv, _EmissiveBlendFlowTexRotation))).rg * 2.0 - 1.0;

                float2 maskUv = IN.sourceUv * _EmissiveBlendBaseTex_ST.xy + _EmissiveBlendBaseTex_ST.zw;
                float2 rawBlendUv;
                if (_EmissiveBlendSourceFlow > 0.5)
                {
                    // Source emissive_scroll_blended_pass: the flow map's RG *is* the UV the
                    // emissive texture is read at, then scrolled by $emissiveBlendScrollVector.
                    half2 flowAsUv = flowVector * 0.5 + 0.5;
                    // the flow map holds D3D texcoords (v down); Unity's v runs up
                    float2 d3dUv = flowAsUv + scroll;
                    rawBlendUv = float2(d3dUv.x, 1.0 - d3dUv.y) * _EmissiveBlendTex_ST.xy + _EmissiveBlendTex_ST.zw;
                }
                else
                {
                    // Legacy: flow map is a stationary UV warp over the mesh UVs.
                    float2 blendUv = baseUv * _EmissiveBlendTex_ST.xy + _EmissiveBlendTex_ST.zw;
                    rawBlendUv = blendUv + scroll + flowVector * _EmissiveBlendFlowDistortion;
                }
                rawBlendUv = SourceRotateUv(rawBlendUv, _EmissiveBlendTexRotation);
                // frac() wraps (the sampler is borrowed from _MainTex, which may clamp); take
                // mip derivatives from the unwrapped UV so the wrap seam doesn't draw a line.
                float2 blendDx = ddx(rawBlendUv);
                float2 blendDy = ddy(rawBlendUv);
                float2 distortedBlendUv = SourceFlipbookUv(frac(rawBlendUv), _EmissiveBlendAnimation,
                    _EmissiveBlendTex_TexelSize.xy, -1.0);
                #if defined(UNITY_SEPARATE_TEXTURE_SAMPLER)
                half3 blendSample = _EmissiveBlendTex.SampleGrad(sampler_MainTex, distortedBlendUv, blendDx, blendDy).rgb;
                #else
                half3 blendSample = tex2Dgrad(_EmissiveBlendTex, distortedBlendUv, blendDx, blendDy).rgb;
                #endif
                // emissive_scroll_blended_pass: result = base.rgb * emissive.rgb * tint * strength, so the
                // mask colours the glow (a red mask makes red lines), read as sRGB.
                half3 blendMask = UNITY_SAMPLE_TEX2D_SAMPLER(_EmissiveBlendBaseTex, _MainTex,
                    SourceRotateUv(maskUv, _EmissiveBlendBaseTexRotation)).rgb;
                if (_EmissiveBlendBaseIsLinear > 0.5)
                    blendMask = GammaToLinearSpace(blendMask);
                half flicker = 1.0 - _EmissiveBlendFlicker *
                    (0.5 + 0.5 * sin(timeValue * 7.0 + baseUv.x * 13.0 + baseUv.y * 9.0));
                half3 scrollingEmission = blendSample * blendMask *
                    NowEmissive * flicker;
                o.Emission += scrollingEmission;
            }
            float2 envMaskUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _EnvMapMask_ST), _EnvMapMaskRotation);
            // Source gives $normalmapalphaenvmapmask precedence over a separate mask.
            half envMask = _NormalMapAlphaEnvMapMaskEnabled > 0.5
                ? normalSample.a
                : _HasEnvMapMask > 0.5 ? UNITY_SAMPLE_TEX2D_SAMPLER(_EnvMapMask, _MainTex, envMaskUv).r : 1.0;
            // The normal map is imported as a Unity normal map, which drops its alpha channel, so
            // the importer saves that alpha (Source's phong / envmap mask) as a separate texture.
            half normalAlphaMask = _HasPhongMaskTex > 0.5
                ? UNITY_SAMPLE_TEX2D_SAMPLER(_PhongMaskTex, _MainTex, normalUv).r
                : 1.0;
            if (_SFMShading > 0.5)
            {
                if (_SourceSkinPath > 0.5)
                {
                    // skin shader: lerp(base alpha, spec mask, $normalmapalphaenvmapmask), then $invertphongmask
                    half specMaskSource = _BaseMapAlphaPhongMask > 0.5 ? baseAlpha : normalAlphaMask;
                    envMask = _NormalMapAlphaEnvMapMaskEnabled > 0.5 ? specMaskSource : baseAlpha;
                    if (_InvertPhongMask > 0.5)
                        envMask = 1.0 - envMask;
                }
                else if (_BaseAlphaEnvMapMask > 0.5)
                    envMask = 1.0 - baseAlpha; // Source reads this mask backwards: a solid alpha does not reflect
                else if (_NormalMapAlphaEnvMapMaskEnabled > 0.5)
                    envMask = normalAlphaMask;
            }
            o.Specular = _EnvMapEnabled * envMask;

            half phongExponent = _PhongExponent;
            // r = exponent, g = albedo tint amount, a = rim mask
            half4 exponentSample = half4(1.0, 0.0, 0.0, 1.0);
            if (_HasPhongExponentTexture > 0.5)
            {
                float2 exponentUv = _MasksFollowBase > 0.5 ? baseUv : SourceRotateUv(baseSourceUv, _PhongExponentTextureRotation);
                // Source exponent maps store per-pixel exponent in red; alpha is reserved
                // for rim masks in VMTs that enable $rimmask.
                exponentSample = UNITY_SAMPLE_TEX2D_SAMPLER(_PhongExponentTexture, _MainTex, exponentUv);
                phongExponent *= exponentSample.r;
            }
            phongExponent = max(1.0, phongExponent);
            o.Gloss = saturate(1.0 - sqrt(2.0 / (phongExponent + 2.0)));

            half phongMask = _BaseMapAlphaPhongMask > 0.5 ? baseAlpha : normalAlphaMask;
            if (_InvertPhongMask > 0.5)
                phongMask = 1.0 - phongMask;
            half hasExponentTexture = step(0.5, _HasPhongExponentTexture);
            o.SfmData = half4(
                phongMask,
                _RimMask > 0.5 ? exponentSample.a : 1.0,
                _PhongAlbedoTint > 0.5 ? exponentSample.g * hasExponentTexture : 0.0,
                saturate(illumMask * _SelfIllum));
            o.SfmSelfIllum = saturate(illumMask3 * _SelfIllum);
            // Source: the albedo tint (exponent map green, pre-$color albedo) and $phongtint are exclusive.
            o.SfmSpecTint = _PhongAlbedoTint > 0.5 && _HasPhongExponentTexture > 0.5
                ? lerp(half3(1.0, 1.0, 1.0), rawAlbedo, exponentSample.g)
                : _PhongTint.rgb;
            o.SfmExponent = _PhongExponentFromTexture > 0.5 && _HasPhongExponentTexture > 0.5
                ? 1.0 + 149.0 * exponentSample.r
                : max(1.0, _PhongExponent);
            o.SfmWorldPos = IN.worldPos;
            o.SfmBaked = _SourceStaticLighting > 0.5 ? IN.color.rgb : half3(0.0, 0.0, 0.0);
        }

        // $selfillumtint as Source uses it (raw, may be negative); older materials only have the colour.
        half3 SourceSelfIllumTint()
        {
            if (NowIllum.a > 0.5) return NowIllum.rgb;
            return _SelfIllumTintRaw.w > 0.5 ? (half3)_SelfIllumTintRaw.rgb : _SelfIllumTint.rgb;
        }

        // How much of this pixel's final colour is glow ($selfillum + emissive blend), 0..1.
        half SourceGlowFraction(SourceSurfaceOutput o, half3 color)
        {
            half3 glow = o.Emission;
            if (_SFMShading > 0.5)
                glow += max(o.Albedo * SourceSelfIllumTint() * _SelfIllumStrength * o.SfmSelfIllum, 0.0) *
                    (SourcePremultiplied() ? o.Alpha : 1.0);
            half glowPeak = max(glow.r, max(glow.g, glow.b));
            half colorPeak = max(color.r, max(color.g, color.b));
            return saturate(glowPeak / max(colorPeak, 1e-4));
        }

        // Transparent Source surfaces draw after the SFM fog quad, so they fog themselves here.
        // Solid surfaces write (1 - glow) to alpha: the SFM Fog and AO quads read it back and leave
        // glowing pixels at full brightness (see SFM_DepthFog / SFM_ScreenAO).
        void SourceFinalColor(Input IN, SourceSurfaceOutput o, inout fixed4 color)
        {
            half glow = 0.0;
            #if !defined(UNITY_PASS_FORWARDADD)
            if (_SFMGlowIgnoresFX > 0.5)
                glow = SourceGlowFraction(o, color.rgb);
            #endif

            if (_Mode > 1.5 && _SFMFogReceive > 0.5 && fmod(_SFMStencil, 128.0) < 16.0)
            {
                half4 fog = SFMFogAt(IN.worldPos);
                fog.a *= 1.0 - glow;
                #if defined(UNITY_PASS_FORWARDADD)
                color.rgb *= 1.0 - fog.a;
                #else
                half3 fogColor = SourcePremultiplied() ? fog.rgb * color.a : fog.rgb;
                color.rgb = _Mode > 2.5 ? color.rgb * (1.0 - fog.a) : lerp(color.rgb, fogColor, fog.a);
                #endif
            }

            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
            {
                float4 fogClipPos = UnityWorldToClipPos(IN.worldPos);
                UNITY_CALC_FOG_FACTOR(fogClipPos.z);
                half3 unityFog = unity_FogColor.rgb;
                #if defined(UNITY_PASS_FORWARDADD)
                unityFog = 0;
                #endif
                if (_Mode > 2.5)
                    unityFog = 0;
                else if (SourcePremultiplied())
                    unityFog *= color.a;
                color.rgb = lerp(unityFog, color.rgb, saturate(unityFogFactor));
            }
            #endif

            // (with the toggle off glow is 0, so solid surfaces get the full fog / AO as before)
            if (_Mode < 1.5)
            {
                #if defined(UNITY_PASS_FORWARDADD)
                color.a = 0.0; // extra lights blend One One: leave the base pass's glow value alone
                #else
                color.a = 1.0 - glow;
                #endif
            }
        }

        // Source's $envmap reflection. A named cubemap is sampled sharp (Source never blurs envmaps)
        // using the reflection vector in Source world axes, because the cubemap faces were saved
        // in Source space. Without one, Unity's reflection probe stands in for env_cubemap.
        half3 SourceEnvReflection(half3 normal, half3 view, UnityGI gi)
        {
            half3 reflection = gi.indirect.specular;
            if (_HasEnvCube > 0.5)
            {
                half3 r = reflect(-view, normal);
                // Unity (x, y, z) = Source (-y, z, x)
                reflection = UNITY_SAMPLE_TEXCUBE_SAMPLER_LOD(_EnvCube, unity_SpecCube0, half3(r.z, -r.x, r.y), 0).rgb;
                // In SFM env_cubemap is the MAP's cubemap, so a dark or foggy map dims the reflection.
                // Keep the material's (SFM model-view) cubemap for its look, but scale it by how bright
                // the scene's reflection probe is around that direction, never above the SFM level.
                if (_EnvFollowScene > 0.5)
                {
                    half3 sceneAvg = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, r, 6), unity_SpecCube0_HDR);
                    half3 cubeAvg = UNITY_SAMPLE_TEXCUBE_SAMPLER_LOD(_EnvCube, unity_SpecCube0, half3(r.z, -r.x, r.y), 8).rgb;
                    half3 lum = half3(0.2126, 0.7152, 0.0722);
                    reflection *= saturate(dot(sceneAvg, lum) / max(dot(cubeAvg, lum), 1e-3));
                }
            }
            return reflection;
        }

        // vertexlit_and_unlit_generic_ps2x: the masked, tinted reflection is squared by $envmapcontrast and
        // then desaturated by $envmapsaturation. Contrast 1 (all Combine metal) darkens it a lot.
        half3 SourceEnvContrast(half3 env)
        {
            env = lerp(env, env * env, saturate(_EnvMapContrast));
            half grey = dot(env, half3(0.299, 0.587, 0.114));
            return lerp(grey.xxx, env, saturate(_EnvMapSaturation));
        }

        // VertexLitGeneric / skin shader lighting the way Source Filmmaker evaluates it.
        half4 SourceLightingSFM(SourceSurfaceOutput s, half3 viewDir, UnityGI gi)
        {
            half3 normal = normalize(s.Normal);
            half3 lightDir = normalize(gi.light.dir);
            half3 view = normalize(viewDir);
            half nDotL = dot(normal, lightDir);
            half nDotV = saturate(dot(normal, view));

            // $phong forces half-Lambert diffuse unless $phongdisablehalflambert is set.
            half useHalfLambert = max(step(0.5, _HalfLambert),
                step(0.5, _Phong) * (1.0 - step(0.5, _PhongDisableHalfLambert)));
            // SFM session lights are "projected lights": plain Lambert, no light warp, no rim (skin_ps30, flashlight variant).
            if (SourceSfmLightActive > 0.5) useHalfLambert = 0.0;
            half lambert = saturate(nDotL);
            half wrapped = saturate(nDotL * 0.5 + 0.5);
            half3 diffuseResponse;
            if (_HasLightWarpTexture > 0.5 && SourceSfmLightActive < 0.5)
            {
                // common_vertexlitgeneric DiffuseTerm: with a light warp the half-Lambert value is NOT
                // squared; the warp is read at it and doubled. tex1D reads (f, f) in D3D; Unity's v runs
                // bottom-up, so the matching row is 1 - f.
                half warpIn = lerp(lambert, wrapped, useHalfLambert);
                float2 warpInset = _LightWarpTexture_TexelSize.xy * 0.5;
                float2 warpUv = clamp(float2(warpIn, 1.0 - warpIn), warpInset, 1.0 - warpInset);
                diffuseResponse = 2.0 * UNITY_SAMPLE_TEX2D_SAMPLER(_LightWarpTexture, _MainTex, warpUv).rgb;
            }
            else
                diffuseResponse = lerp(lambert, wrapped * wrapped, useHalfLambert).xxx;

            half3 directLight = gi.light.color;
            #if defined(UNITY_PASS_FORWARDADD)
            half3 ambientLight = 0;
            #else
            half3 ambientLight = gi.indirect.diffuse;
            #endif
            half3 color = s.Albedo * (directLight * diffuseResponse + ambientLight);

            // $selfillum replaces the diffuse lighting where the (RGB) mask is set
            half3 illum = s.SfmSelfIllum;
            half illumBoost = _SelfIllumStrength;
            if (_SelfIllumFresnel.w > 0.0)
            {
                // $selfillumfresnel: the glow changes with the viewing angle (skin / vertexlit bump shaders).
                illum *= saturate(pow(max(nDotV, 1e-4), _SelfIllumFresnel.z) * _SelfIllumFresnel.x + _SelfIllumFresnel.y);
                illumBoost *= _SelfIllumFresnel.w;
            }
            #if defined(UNITY_PASS_FORWARDADD)
            color *= 1.0 - illum;
            #else
            color = lerp(color, s.Albedo * SourceSelfIllumTint() * illumBoost, illum);
            color = max(color, 0.0); // Source clamps the diffuse part before adding specular
            #endif

            // $phongfresnelranges "[min mid max]" over a squared view-angle term
            half fresnelBase = 1.0 - nDotV;
            fresnelBase *= fresnelBase;
            half fresnel = fresnelBase > 0.5
                ? lerp(_PhongFresnelRanges.y, _PhongFresnelRanges.z, fresnelBase * 2.0 - 1.0)
                : lerp(_PhongFresnelRanges.x, _PhongFresnelRanges.y, fresnelBase * 2.0);

            half3 specular = 0;
            if (_Phong > 0.5)
            {
                half3 reflected = reflect(-view, normal);
                half rDotL = saturate(dot(reflected, lightDir));
                half specBase = pow(rDotL, max(1.0, s.SfmExponent));
                half3 spec3 = specBase.xxx;
                half fresnelMultiply = fresnel;
                if (_HasPhongWarpTexture > 0.5)
                {
                    // skin_ps20b: the warp is read at (pow(R.L, k), ranged fresnel) before N.L, and then
                    // replaces the fresnel-ranges multiply (D3D v -> Unity 1 - v).
                    float2 phongWarpInset = _PhongWarpTexture_TexelSize.xy * 0.5;
                    float2 phongWarpUv = clamp(float2(saturate(specBase), 1.0 - saturate(fresnel)), phongWarpInset, 1.0 - phongWarpInset);
                    spec3 *= UNITY_SAMPLE_TEX2D_SAMPLER(_PhongWarpTexture, _MainTex, phongWarpUv).rgb;
                    fresnelMultiply = 1.0;
                }
                specular = directLight * spec3 * lambert * fresnelMultiply * s.SfmData.x * NowPhongBoost;

                if (_RimLight > 0.5 && SourceSfmLightActive < 0.5)
                {
                    half rimFresnel = fresnelBase * fresnelBase;
                    half rimMultiply = s.SfmData.y * rimFresnel;
                    half3 rimLight = directLight * pow(rDotL, max(0.1, _RimLightExponent)) * lambert * rimMultiply;
                    specular = max(specular, rimLight);
                    #if !defined(UNITY_PASS_FORWARDADD)
                    // ambient rim only on surfaces that face upward, like Source's ambient cube rim
                    specular += gi.indirect.diffuse * _RimLightBoost * saturate(rimMultiply * normal.y);
                    #endif
                }
            }
            specular *= s.SfmSpecTint; // skin_ps20b tints the combined phong + rim term
            color += specular;

            #if !defined(UNITY_PASS_FORWARDADD)
            half envFresnel = lerp(1.0, fresnel, saturate(_EnvMapFresnel));
            if (s.Specular > 0.0)
                color += SourceEnvContrast(SourceEnvReflection(normal, view, gi) * NowEnvTint * s.Specular * envFresnel);
            // Source sums unclamped (a negative tint or mod2x albedo can subtract), then clamps.
            color = max(color, 0.0);
            if (SourcePremultiplied())
                color *= s.Alpha;
            #else
            color = max(color, 0.0);
            if (_Mode > 1.5)
                color *= s.Alpha;
            #endif

            return half4(color, s.Alpha);
        }

        half4 LightingSourcePhong(SourceSurfaceOutput s, half3 viewDir, UnityGI gi)
        {
            // Swap Unity's distance falloff for SFM's on imported session lights; cone, gobo and shadows stay.
            // (Unity does not call LightingSourcePhong_GI in the forward-add pass, so it has to happen here.)
            #if defined(UNITY_PASS_FORWARDADD) && defined(SPOT)
            if (_SfmLightCount > 0.5)
            {
                int sfmLight = SfmFindLight(_WorldSpaceLightPos0.xyz, normalize(unity_WorldToLight[2].xyz));
                if (sfmLight >= 0)
                {
                    SourceSfmLightActive = 1.0;
                    float4 lightCoord = mul(unity_WorldToLight, float4(s.SfmWorldPos, 1.0));
                    float unityFalloff = tex2D(_LightTextureB0, dot(lightCoord.xyz, lightCoord.xyz).xx).r;
                    float sfmFalloff = SfmFalloff(sfmLight, distance(s.SfmWorldPos, _WorldSpaceLightPos0.xyz));
                    gi.light.color *= sfmFalloff / (max(unityFalloff, 1e-4) * _SfmLightPos[sfmLight].w);
                    gi.light.color *= SFM_GOBO_TINT(sfmLight, saturate(lightCoord.xy / lightCoord.w + 0.5), sampler_MainTex);
                }
            }
            #endif
            // A map's static prop with VRAD's baked vertex lighting: like Source, that light (sun, bounce, sky)
            // replaces the real-time lights and the ambient, so the prop matches the lightmapped world around it.
            if (_SourceStaticLighting > 0.5)
            {
                #if defined(UNITY_PASS_FORWARDADD)
                // (an SFM session light is a projected light: Source adds it on top of the baked light)
                if (SourceSfmLightActive < 0.5) return half4(0.0, 0.0, 0.0, s.Alpha);
                #else
                gi.light.color = half3(0.0, 0.0, 0.0);
                gi.indirect.diffuse = s.SfmBaked * (_SourceBspWorldGrade.w > 0.5 ? _SourceBspWorldGrade.rgb : half3(1.0, 1.0, 1.0));
                #endif
            }
            if (_SFMShading > 0.5)
                return SourceLightingSFM(s, viewDir, gi);

            half3 normal = normalize(s.Normal);
            half3 lightDir = normalize(gi.light.dir);
            half3 view = normalize(viewDir);
            half nDotL = dot(normal, lightDir);
            half diffuse = _HalfLambert > 0.5
                ? pow(saturate(nDotL * 0.5 + 0.5), 2.0)
                : saturate(nDotL);

            half3 diffuseResponse = diffuse.xxx;
            if (_HasLightWarpTexture > 0.5)
            {
                float2 warpInset = _LightWarpTexture_TexelSize.xy * 0.5;
                float2 warpUv = clamp(float2(saturate(diffuse), 0.5), warpInset, 1.0 - warpInset);
                diffuseResponse = UNITY_SAMPLE_TEX2D_SAMPLER(_LightWarpTexture, _MainTex, warpUv).rgb;
            }
            half3 directLight = gi.light.color;
            half directLuminance = dot(directLight, half3(0.2126, 0.7152, 0.0722));
            directLight = lerp(directLight, directLuminance.xxx, saturate(_LightingNeutrality));
            half3 indirectLight = gi.indirect.diffuse;
            half indirectLuminance = dot(indirectLight, half3(0.2126, 0.7152, 0.0722));
            indirectLight = lerp(indirectLight, indirectLuminance.xxx, saturate(_LightingNeutrality));
            // ForwardAdd runs once per extra light over the WHOLE mesh, not just the
            // lit area. Anything that is not per-light (ambient, reflections, rim,
            // emission) must only be added in the base pass, otherwise every mesh
            // touching a light's range gets brighter as a flat box.
            #if defined(UNITY_PASS_FORWARDADD)
            half3 ambientTerm = 0;
            #else
            half3 ambientTerm = indirectLight + _AmbientLift;
            #endif
            half3 color = s.Albedo * (directLight * diffuseResponse + ambientTerm);

            half3 reflectedLight = reflect(-lightDir, normal);
            half gloss = saturate(s.Gloss);
            half phongExponent = max(1.0, 2.0 / max(0.0001, (1.0 - gloss) * (1.0 - gloss)) - 2.0);
            half phong = pow(saturate(dot(reflectedLight, view)), phongExponent);
            half fresnelAmount = pow(1.0 - saturate(dot(normal, view)), max(0.01, _PhongFresnelRanges.z));
            half fresnel = lerp(_PhongFresnelRanges.x, _PhongFresnelRanges.y, fresnelAmount);
            half phongDiffuse = _PhongDisableHalfLambert > 0.5 ? saturate(nDotL) : diffuse;
            half3 phongWarpTint = 1.0;
            if (_HasPhongWarpTexture > 0.5)
            {
                float2 warpInset = _PhongWarpTexture_TexelSize.xy * 0.5;
                float2 warpUv = clamp(float2(saturate(phong), saturate(fresnelAmount)), warpInset, 1.0 - warpInset);
                phongWarpTint = UNITY_SAMPLE_TEX2D_SAMPLER(_PhongWarpTexture, _MainTex, warpUv).rgb;
            }
            half3 phongColor = _PhongTint.rgb * phongWarpTint * phong * NowPhongBoost * phongDiffuse * fresnel * _Phong;
            if (_PhongAlbedoTint > 0.5) phongColor *= s.Albedo;
            color += phongColor * directLight;

            #if !defined(UNITY_PASS_FORWARDADD)
            half envFresnel = pow(1.0 - saturate(dot(normal, view)), 5.0);
            half envFresnelWeight = lerp(1.0, envFresnel, saturate(_EnvMapFresnel));
            if (s.Specular > 0.0)
                color += SourceEnvContrast(SourceEnvReflection(normal, view, gi) * NowEnvTint * s.Specular * envFresnelWeight);

            half rim = pow(1.0 - saturate(dot(normal, view)), max(0.1, _RimLightExponent)) * _RimLight * _RimLightBoost;
            color += _PhongTint.rgb * rim;
            if (SourcePremultiplied())
                color *= s.Alpha;
            color = max(color, 0.0); // the surface shader adds o.Emission itself
            #else
            color = max(color, 0.0);
            // ForwardAdd blends One One, which ignores alpha. Scale by alpha for
            // Translucent/Additive so transparent parts of a quad don't light up.
            if (_Mode > 1.5)
                color *= s.Alpha;
            #endif

            return half4(color, s.Alpha);
        }

        void LightingSourcePhong_GI(SourceSurfaceOutput s, UnityGIInput data, inout UnityGI gi)
        {
            #if !defined(UNITY_PASS_FORWARDADD)
            // With its own cubemap the material never reads the probe, so skip that work.
            if (_EnvMapEnabled > 0.5 && _HasEnvCube < 0.5)
            {
                // Source's env_cubemap reflections are mirror-sharp; the SFM path matches that.
                half smoothness = _SFMShading > 0.5 ? 1.0 : s.Gloss;
                Unity_GlossyEnvironmentData environment = UnityGlossyEnvironmentSetup(smoothness, data.worldViewDir, s.Normal, _EnvMapTint.rgb);
                gi = UnityGlobalIllumination(data, 1.0, s.Normal, environment);
                if (_SourceAmbientCube > 0.5) gi.indirect.diffuse = SourceAmbientCubeAt(s.Normal);
                return;
            }
            #endif
            gi = UnityGlobalIllumination(data, 1.0, s.Normal);
            #if !defined(UNITY_PASS_FORWARDADD)
            if (_SourceAmbientCube > 0.5) gi.indirect.diffuse = SourceAmbientCubeAt(s.Normal);
            #endif
        }
        ENDCG
    }
    FallBack Off
    CustomEditor "SourceVMTUnity2022.Editor.SourceMaterialStudioGUI_SFMStyle"
}
