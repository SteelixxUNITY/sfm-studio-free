Shader "Source/SourceParticle (Lit Legacy)"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Texture", 2D) = "white" {}
        [MainColor] _Color ("Base Tint", Color) = (1,1,1,1)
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
        _DetailBlendFactor ("Detail Blend", Range(0,1)) = 1
        [Enum(Modulate2X,0,Add,1,AlphaBlend,2,Crossfade,3)] _DetailBlendMode ("Detail Blend Mode", Float) = 0
        _DetailNormalMap ("Detail Normal", 2D) = "bump" {}
        _DetailNormalScale ("Detail Normal Strength", Range(0,5)) = 1
        _LightWarpTexture ("Light Warp Ramp", 2D) = "white" {}
        _EnvMapMask ("Environment Mask", 2D) = "white" {}
        _EnvMapTint ("Environment Tint", Color) = (1,1,1,1)
        _EnvMapFresnel ("Environment Fresnel", Range(0,1)) = 0
        _NormalMapAlphaEnvMapMaskEnabled ("Use Normal Alpha for Environment Mask", Float) = 0
        _SelfIllumMask ("Self Illumination Mask", 2D) = "white" {}
        _SelfIllumTint ("Self Illumination Tint", Color) = (1,1,1,1)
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
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="VertexLit" }
        LOD 250
        Cull [_Cull]
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]

        CGPROGRAM
        #pragma target 3.0
        #pragma surface SourceSurf SourcePhong fullforwardshadows addshadow keepalpha vertex:SourceVertex exclude_path:deferred exclude_path:prepass nodynlightmap nolppv
        #pragma multi_compile_instancing

        #include "UnityCG.cginc"
        #include "UnityStandardUtils.cginc"
        #include "UnityPBSLighting.cginc"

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
        fixed4 _Color;
        fixed4 _Color2;
        fixed4 _EnvMapTint;
        fixed4 _SelfIllumTint;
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
        half _Phong;
        half _PhongAlbedoTint;
        half _PhongDisableHalfLambert;
        half _HalfLambert;
        half _BlendTintByBaseAlphaEnabled;
        half _EnvMapFresnel;
        half _VertexColor;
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

        struct Input
        {
            float2 sourceUv;
            float4 color : COLOR;
            float3 worldNormal; INTERNAL_DATA
            fixed facing : VFACE;
        };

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

        float2 SourceFlipbookUv(float2 uv, half4 animation, float2 texelSize)
        {
            if (_FlipbookEnabled <= 0.5)
                return uv;
            float frameCount = max(1.0, floor(animation.x + 0.5));
            float columns = max(1.0, floor(animation.y + 0.5));
            float rows = max(1.0, floor(animation.z + 0.5));
            if (frameCount <= 1.0 || animation.w <= 0.0)
                return uv;

            float frame = floor(_Time.y * animation.w * max(_AnimationSpeed, 0.0));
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
            currentUv = SourceFlipbookUvForFrame(uv, currentFrame, frameCount,
                columns, rows, texelSize);
            nextUv = SourceFlipbookUvForFrame(uv, nextFrame, frameCount,
                columns, rows, texelSize);
        }

        void SourceSurf(Input IN, inout SurfaceOutput o)
        {
            float2 baseSourceUv = SourceTextureUv(IN.sourceUv, _MainTex_ST);
            if (_BaseDistortionEnabled > 0.5 && _BaseDistortionStrength > 0.0)
            {
                float2 distortionUv = SourceTextureUv(baseSourceUv, _BaseDistortionMap_ST) +
                    _BaseDistortionScrollVector.xy * _Time.y;
                half2 distortion = UNITY_SAMPLE_TEX2D_SAMPLER(_BaseDistortionMap, _MainTex, distortionUv).rg * 2.0 - 1.0;
                baseSourceUv += distortion * _BaseDistortionStrength;
            }
            float2 baseUv = SourceRotateUv(baseSourceUv, _SourceTextureRotation) + _BaseScrollVector.xy * _Time.y;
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
            fixed4 baseColor = baseSample * _Color;
            if (_BlendTintByBaseAlphaEnabled > 0.5)
                baseColor.rgb = baseSample.rgb * lerp(_Color.rgb, _Color2.rgb, saturate(baseSample.a));
            baseColor.rgb *= lerp(1.0, IN.color.rgb, saturate(_VertexColor));
            baseColor.a *= lerp(1.0, IN.color.a, saturate(_VertexAlpha));

            if (_Mode > 0.5 && _Mode < 1.5)
                clip(baseColor.a - _Cutoff);

            float2 detailUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _DetailTex_ST), _DetailTexRotation) * _DetailScale +
                _DetailScrollVector.xy * _Time.y;
            detailUv = SourceFlipbookUv(detailUv, _DetailAnimation, _DetailTex_TexelSize.xy);
            fixed4 detailSample = UNITY_SAMPLE_TEX2D_SAMPLER(_DetailTex, _MainTex, detailUv);
            half detailFactor = saturate(_DetailBlendFactor);
            if (_DetailBlendMode < 0.5)
            {
                // Source mode 0 keeps 0.5 neutral while brightening and darkening detail.
                baseColor.rgb *= lerp(1.0, detailSample.rgb * 2.0, detailFactor);
            }
            else if (_DetailBlendMode < 1.5)
            {
                baseColor.rgb += detailSample.rgb * detailFactor;
            }
            else if (_DetailBlendMode < 2.5)
            {
                baseColor.rgb = lerp(baseColor.rgb, detailSample.rgb, detailSample.a * detailFactor);
            }
            else
            {
                baseColor.rgb = lerp(baseColor.rgb, detailSample.rgb, detailFactor);
            }

            o.Albedo = baseColor.rgb;
            o.Alpha = baseColor.a;
            float2 normalUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _BumpMap_ST), _BumpMapRotation) + _BumpScrollVector.xy * _Time.y;
            normalUv = SourceFlipbookUv(normalUv, _BumpAnimation, _BumpMap_TexelSize.xy);
            half4 normalSample = UNITY_SAMPLE_TEX2D_SAMPLER(_BumpMap, _MainTex, normalUv);
            o.Normal = UnpackScaleNormal(normalSample, _BumpScale);
            if (_HasDetailNormal > 0.5)
            {
                float2 detailNormalUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _DetailNormalMap_ST), _DetailNormalMapRotation) * _DetailScale +
                    _DetailNormalScrollVector.xy * _Time.y;
                detailNormalUv = SourceFlipbookUv(detailNormalUv, _DetailNormalAnimation, _DetailNormalMap_TexelSize.xy);
                half3 detailNormal = UnpackScaleNormal(UNITY_SAMPLE_TEX2D_SAMPLER(_DetailNormalMap, _MainTex, detailNormalUv), _DetailNormalScale);
                o.Normal = BlendNormals(o.Normal, detailNormal);
            }

            // With Cull Off (or Front) the back of a polygon is visible too. Its surface faces the
            // other way, so flip the normal there; otherwise the back is lit as if it were the front.
            if (IN.facing < 0.0)
                o.Normal.z = -o.Normal.z;

            float2 selfIllumUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _SelfIllumMask_ST), _SelfIllumMaskRotation);
            selfIllumUv = SourceFlipbookUv(selfIllumUv, _SelfIllumAnimation, _SelfIllumMask_TexelSize.xy);
            half illumMask = _HasSelfIllumMask > 0.5
                ? UNITY_SAMPLE_TEX2D_SAMPLER(_SelfIllumMask, _MainTex, selfIllumUv).r
                : baseSample.a;
            o.Emission = baseColor.rgb * _SelfIllumTint.rgb * illumMask * _SelfIllum * _SelfIllumStrength;

            if (_EmissiveBlendEnabled > 0.5)
            {
                half timeValue = _Time.y;
                float2 scroll = (_EmissiveBlendScrollVector.xy + _EmissiveBlendTextureScrollVector.xy) * timeValue;
                float2 flowUv = baseUv * _EmissiveBlendFlowTex_ST.xy + _EmissiveBlendFlowTex_ST.zw;
                half2 flowVector = UNITY_SAMPLE_TEX2D_SAMPLER(_EmissiveBlendFlowTex, _MainTex,
                    frac(SourceRotateUv(flowUv, _EmissiveBlendFlowTexRotation))).rg * 2.0 - 1.0;

                float2 blendUv = baseUv * _EmissiveBlendTex_ST.xy + _EmissiveBlendTex_ST.zw;
                float2 maskUv = baseUv * _EmissiveBlendBaseTex_ST.xy + _EmissiveBlendBaseTex_ST.zw;
                // Distortion is a stationary UV warp. Only the scroll-speed controls
                // animate the emissive texture; wrapping keeps offsets inside its UVs.
                float2 distortedBlendUv = frac(SourceRotateUv(
                    blendUv + scroll + flowVector * _EmissiveBlendFlowDistortion,
                    _EmissiveBlendTexRotation));
                half3 blendSample = UNITY_SAMPLE_TEX2D_SAMPLER(_EmissiveBlendTex, _MainTex,
                    SourceFlipbookUv(distortedBlendUv, _EmissiveBlendAnimation,
                        _EmissiveBlendTex_TexelSize.xy)).rgb;
                half blendMask = UNITY_SAMPLE_TEX2D_SAMPLER(_EmissiveBlendBaseTex, _MainTex,
                    SourceRotateUv(maskUv, _EmissiveBlendBaseTexRotation)).r;
                half flicker = 1.0 - _EmissiveBlendFlicker *
                    (0.5 + 0.5 * sin(timeValue * 7.0 + baseUv.x * 13.0 + baseUv.y * 9.0));
                half3 scrollingEmission = blendSample * blendMask *
                    _EmissiveBlendTint.rgb * _EmissiveBlendStrength * flicker;
                o.Emission += scrollingEmission;
            }
            float2 envMaskUv = SourceRotateUv(SourceTextureUv(IN.sourceUv, _EnvMapMask_ST), _EnvMapMaskRotation);
            // Source gives $normalmapalphaenvmapmask precedence over a separate mask.
            half envMask = _NormalMapAlphaEnvMapMaskEnabled > 0.5
                ? normalSample.a
                : _HasEnvMapMask > 0.5 ? UNITY_SAMPLE_TEX2D_SAMPLER(_EnvMapMask, _MainTex, envMaskUv).r : 1.0;
            o.Specular = _EnvMapEnabled * envMask;

            half phongExponent = _PhongExponent;
            if (_HasPhongExponentTexture > 0.5)
            {
                float2 exponentUv = SourceRotateUv(baseSourceUv, _PhongExponentTextureRotation);
                // Source exponent maps store per-pixel exponent in red; alpha is reserved
                // for rim masks in VMTs that enable $rimmask.
                phongExponent *= UNITY_SAMPLE_TEX2D_SAMPLER(_PhongExponentTexture, _MainTex, exponentUv).r;
            }
            phongExponent = max(1.0, phongExponent);
            o.Gloss = saturate(1.0 - sqrt(2.0 / (phongExponent + 2.0)));
        }

        half4 LightingSourcePhong(SurfaceOutput s, half3 viewDir, UnityGI gi)
        {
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
            half3 phongColor = _PhongTint.rgb * phongWarpTint * phong * _PhongBoost * phongDiffuse * fresnel * _Phong;
            if (_PhongAlbedoTint > 0.5) phongColor *= s.Albedo;
            color += phongColor * directLight;

            #if !defined(UNITY_PASS_FORWARDADD)
            half envFresnel = pow(1.0 - saturate(dot(normal, view)), 5.0);
            half envFresnelWeight = lerp(1.0, envFresnel, saturate(_EnvMapFresnel));
            color += gi.indirect.specular * _EnvMapTint.rgb * s.Specular * envFresnelWeight;

            half rim = pow(1.0 - saturate(dot(normal, view)), max(0.1, _RimLightExponent)) * _RimLight * _RimLightBoost;
            color += _PhongTint.rgb * rim;
            color += s.Emission;
            #else
            // ForwardAdd blends One One, which ignores alpha. Scale by alpha for
            // Translucent/Additive so transparent parts of a quad don't light up.
            if (_Mode > 1.5)
                color *= s.Alpha;
            #endif

            return half4(color, s.Alpha);
        }

        void LightingSourcePhong_GI(SurfaceOutput s, UnityGIInput data, inout UnityGI gi)
        {
            #if !defined(UNITY_PASS_FORWARDADD)
            if (_EnvMapEnabled > 0.5)
            {
                Unity_GlossyEnvironmentData environment = UnityGlossyEnvironmentSetup(s.Gloss, data.worldViewDir, s.Normal, _EnvMapTint.rgb);
                gi = UnityGlobalIllumination(data, 1.0, s.Normal, environment);
                return;
            }
            #endif
            gi = UnityGlobalIllumination(data, 1.0, s.Normal);
        }
        ENDCG
    }
    FallBack Off
    CustomEditor "SourceVMTUnity2022.Editor.SourceMaterialStudioGUI_SFMStyle"
}
