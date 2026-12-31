Shader "Source/SourceRefract"
{
    Properties
    {
        [MainTexture] _RefractTintTexture ("Refraction Tint Texture", 2D) = "white" {}
        [MainColor] _RefractTint ("Refraction Tint", Color) = (1,1,1,1)
        _Color ("Material Tint", Color) = (1,1,1,1)
        _Alpha ("Opacity", Range(0,1)) = 1
        _BumpMap ("Scrolling Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal 1 Strength", Range(0,5)) = 1
        _DetailNormalMap ("Second Scrolling Normal Map", 2D) = "bump" {}
        _DetailNormalScale ("Normal 2 Strength", Range(0,5)) = 1
        _HasDetailNormal ("Use Second Normal Map", Float) = 0
        _BumpAnimation ("Normal 1 Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _DetailNormalAnimation ("Normal 2 Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _DuDvMap ("DuDv Flow Map (signed UV88 offsets)", 2D) = "gray" {}
        _DuDvStrength ("DuDv Flow Strength", Range(0,2)) = 0.25
        _DuDvScrollVector ("DuDv Scroll XY", Vector) = (0,0,0,0)
        _DuDvAnimation ("DuDv Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        [HideInInspector] _HasDuDv ("Use DuDv Flow Map", Float) = 0
        _RefractAmount ("Source Refraction Amount", Range(0,1)) = 0.05
        _RefractDistortionScale ("Refraction Distortion Strength (100 = Source exact)", Range(0,100)) = 5
        [Toggle] _RefractTintUsesBumpUv ("Tint Texture Uses Normal UVs (Source)", Float) = 0
        _RefractTintTextureScale ("Tint Texture Multiplier (Source = 2)", Range(0,4)) = 1
        _BlurAmount ("Refraction Blur", Range(0,2)) = 0
        _RefractTintDistortionMap ("Tint UV Distortion Map", 2D) = "gray" {}
        _RefractTintDistortionStrength ("Tint UV Distortion Strength", Range(0,0.25)) = 0
        _RefractTintDistortionScroll ("Tint Distortion Scroll Speed", Vector) = (0,0,0,0)
        [HideInInspector] _RefractTintDistortionEnabled ("Enable Tint UV Distortion", Float) = 0
        _EnvMapTint ("Reflection Tint", Color) = (1,1,1,1)
        _FresnelReflection ("Mirror Reflection", Range(0,1)) = 1
        _EnvMapContrast ("Reflection Contrast", Range(0,1)) = 0
        _EnvMapSaturation ("Reflection Saturation", Range(0,1)) = 1
        [HDR] _GlassEdgeTint ("Fresnel Edge Tint", Color) = (0.2,0.7,1,1)
        _GlassEdgeStrength ("Fresnel Edge Strength", Range(0,5)) = 0
        _GlassFresnelPower ("Fresnel Edge Power", Range(0.1,10)) = 5
        [HideInInspector] _EnvMapEnabled ("Reflection Enabled", Float) = 0
        _RefractTintScrollVector ("Tint Texture Scroll XY", Vector) = (0,0,0,0)
        _BumpScrollVector ("Normal 1 Scroll XY", Vector) = (0,0,0,0)
        _DetailNormalScrollVector ("Normal 2 Scroll XY", Vector) = (0,0,0,0)
        _RefractTintAnimation ("Tint Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        [HideInInspector] _FlipbookEnabled ("Enable Flipbook Animation", Float) = 0
        [HideInInspector] _AnimationSpeed ("Flipbook Playback Speed", Float) = 1
        [Toggle] _FlipbookSmooth ("Smooth Flipbook (blend between frames)", Float) = 1
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull", Float) = 2
        [HideInInspector] _SourceTextureRotation ("Tint Texture Rotation", Float) = 0
        [HideInInspector] _BumpMapRotation ("Normal 1 Rotation", Float) = 0
        [HideInInspector] _DetailNormalMapRotation ("Normal 2 Rotation", Float) = 0
        [HideInInspector] _SFMFogReceive ("Receive SFM Fog", Float) = 1
        [HideInInspector] [NoScaleOffset] _ProxyTex ("VMT Animation Table", 2D) = "black" {}
        [HideInInspector] _ProxyOn ("Play VMT Animation", Float) = 0
        [HideInInspector] _ProxyPeriod ("VMT Animation Length (s)", Float) = 1
        [HideInInspector] _ProxySpeed ("VMT Animation Speed", Float) = 1
        [HideInInspector] _ProxyUseA ("VMT Animation: Transforms", Vector) = (0,0,0,0)
        [HideInInspector] _ProxyUseB ("VMT Animation: Colors", Vector) = (0,0,0,0)
        [HideInInspector] _ProxyUseC ("VMT Animation: Glow, Frames, Refraction", Vector) = (0,0,0,0)
        [HideInInspector] _MasksFollowBase ("Glow And Exponent Masks Use The Base Texture's UV", Float) = 0
        [HDR] _CoreGlowColor ("Core Glow Color", Color) = (0,0,0,1)
        _CoreGlowFalloff ("Core Glow Center Falloff", Range(0,8)) = 1.5
        _CoreGlowTextureMask ("Core Glow Uses Tint Texture", Range(0,1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Transparent" }
        LOD 100
        Cull [_Cull]
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        // Refraction needs the already rendered scene. This pass is isolated to Source Refract materials.
        GrabPass { "_SourceGrabTexture" }

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "UnityStandardUtils.cginc"
            #include "SFMFog.cginc"
            #include "SourceProxies.cginc"

            half _SFMFogReceive;
            UNITY_DECLARE_SCREENSPACE_TEXTURE(_SourceGrabTexture);
            sampler2D _RefractTintTexture;
            sampler2D _RefractTintDistortionMap;
            sampler2D _BumpMap;
            sampler2D _DetailNormalMap;
            sampler2D _DuDvMap;
            float4 _DuDvMap_ST;
            float4 _DuDvMap_TexelSize;
            half4 _DuDvScrollVector;
            half4 _DuDvAnimation;
            half _DuDvStrength;
            half _HasDuDv;
            float4 _RefractTintTexture_ST;
            float4 _RefractTintDistortionMap_ST;
            float4 _RefractTintTexture_TexelSize;
            float4 _BumpMap_ST;
            float4 _BumpMap_TexelSize;
            float4 _DetailNormalMap_ST;
            float4 _DetailNormalMap_TexelSize;
            float4 _SourceGrabTexture_TexelSize;
            half4 _RefractTint;
            half4 _Color;
            half4 _EnvMapTint;
            half4 _GlassEdgeTint;
            half4 _RefractTintAnimation;
            half4 _BumpAnimation;
            half4 _DetailNormalAnimation;
            half4 _RefractTintScrollVector;
            half4 _BumpScrollVector;
            half4 _DetailNormalScrollVector;
            half _Alpha;
            half _RefractAmount;
            half _RefractDistortionScale;
            half _RefractTintUsesBumpUv;
            half _RefractTintTextureScale;
            half _BlurAmount;
            half _HasDetailNormal;
            half _BumpScale;
            half _DetailNormalScale;
            half _FresnelReflection;
            half _EnvMapContrast;
            half _EnvMapSaturation;
            half _EnvMapEnabled;
            half _GlassEdgeStrength;
            half _GlassFresnelPower;
            half _RefractTintDistortionStrength;
            half _RefractTintDistortionEnabled;
            half4 _RefractTintDistortionScroll;
            half _SourceTextureRotation;
            half _BumpMapRotation;
            half _DetailNormalMapRotation;
            half _AnimationSpeed;
            half _FlipbookEnabled;
            half _FlipbookSmooth;
            half4 _CoreGlowColor;
            half _CoreGlowFalloff;
            half _CoreGlowTextureMask;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 grabPos : TEXCOORD0;
                float4 uvNormals : TEXCOORD1;  // xy = normal 1, zw = normal 2 (rotated, tiled, scrolled)
                float4 uvTint : TEXCOORD2;     // xy = tint texture, zw = tint distortion map
                float3 worldNormal : TEXCOORD3;
                float3 worldTangent : TEXCOORD4;
                float3 worldBitangent : TEXCOORD5;
                float3 worldPos : TEXCOORD6;
                float2 uvDuDv : TEXCOORD7;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 RotateUv(float2 uv, half degrees)
            {
                float sineValue, cosineValue;
                sincos(radians(degrees), sineValue, cosineValue);
                uv -= 0.5;
                uv = float2(cosineValue * uv.x - sineValue * uv.y,
                            sineValue * uv.x + cosineValue * uv.y);
                return uv + 0.5;
            }

            // UVs of the current and next flipbook frame plus the blend between them, so sprite-sheet
            // animation (e.g. 15 fps water normals) moves smoothly instead of stepping frame by frame.
            void FlipbookUvPair(float2 uv, half4 animation, float2 texelSize, out float2 uv0, out float2 uv1, out float blend)
            {
                uv0 = uv; uv1 = uv; blend = 0.0;
                if (_FlipbookEnabled <= 0.5) return;
                float frameCount = max(1.0, floor(animation.x + 0.5));
                float columns = max(1.0, floor(animation.y + 0.5));
                float rows = max(1.0, floor(animation.z + 0.5));
                if (frameCount <= 1.0 || animation.w <= 0.0) return;
                uv = frac(uv);
                float position = _Time.y * animation.w * max(_AnimationSpeed, 0.0);
                float frame = fmod(floor(position), frameCount);
                float nextFrame = fmod(frame + 1.0, frameCount);
                float2 tileSize = float2(1.0 / columns, 1.0 / rows);
                float2 inset = min(texelSize * 0.5, tileSize * 0.49);
                float2 local = clamp(uv * tileSize, inset, tileSize - inset);
                uv0 = float2(fmod(frame, columns), floor(frame / columns)) * tileSize + local;
                uv1 = float2(fmod(nextFrame, columns), floor(nextFrame / columns)) * tileSize + local;
                blend = _FlipbookSmooth > 0.5 ? frac(position) : 0.0;
            }

            float2 FlipbookUv(float2 uv, half4 animation, float2 texelSize)
            {
                if (_FlipbookEnabled <= 0.5) return uv;
                float frameCount = max(1.0, floor(animation.x + 0.5));
                float columns = max(1.0, floor(animation.y + 0.5));
                float rows = max(1.0, floor(animation.z + 0.5));
                if (frameCount <= 1.0 || animation.w <= 0.0) return uv;
                uv = frac(uv);
                float frame = fmod(floor(_Time.y * animation.w * max(_AnimationSpeed, 0.0)), frameCount);
                float2 tileSize = float2(1.0 / columns, 1.0 / rows);
                float2 tile = float2(fmod(frame, columns), floor(frame / columns));
                float2 inset = min(texelSize * 0.5, tileSize * 0.49);
                return tile * tileSize + clamp(uv * tileSize, inset, tileSize - inset);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.grabPos = ComputeGrabScreenPos(o.vertex);

                // Tiling, rotation and scrolling are all linear in UV, so they are done once per vertex
                // instead of once per pixel (same result, three fewer sincos per pixel).
                float timeValue = _Time.y;
                o.uvNormals.xy = RotateUv(v.uv * _BumpMap_ST.xy + _BumpMap_ST.zw, _BumpMapRotation) +
                    _BumpScrollVector.xy * timeValue;
                o.uvNormals.zw = RotateUv(v.uv * _DetailNormalMap_ST.xy + _DetailNormalMap_ST.zw,
                    _DetailNormalMapRotation) + _DetailNormalScrollVector.xy * timeValue;
                o.uvTint.xy = RotateUv(v.uv * _RefractTintTexture_ST.xy + _RefractTintTexture_ST.zw,
                    _SourceTextureRotation) + _RefractTintScrollVector.xy * timeValue;
                o.uvTint.zw = v.uv * _RefractTintDistortionMap_ST.xy + _RefractTintDistortionMap_ST.zw +
                    _RefractTintDistortionScroll.xy * timeValue;

                if (_ProxyOn > 0.5 && _ProxyUseA.y > 0.5) o.uvNormals.xy = SourceProxyUv(v.uv, 2);
                if (_ProxyOn > 0.5 && _ProxyUseA.x > 0.5) o.uvTint.xy = SourceProxyUv(v.uv, 0);

                o.uvDuDv = RotateUv(v.uv * _DuDvMap_ST.xy + _DuDvMap_ST.zw, _BumpMapRotation) +
                    _DuDvScrollVector.xy * timeValue;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldTangent = UnityObjectToWorldDir(v.tangent.xyz);
                o.worldBitangent = cross(o.worldNormal, o.worldTangent) * v.tangent.w * unity_WorldTransformParams.w;
                return o;
            }

            half3 GrabScene(float2 uv)
            {
                uv = UnityStereoTransformScreenSpaceTex(uv);
                return UNITY_SAMPLE_SCREENSPACE_TEXTURE(_SourceGrabTexture, uv).rgb;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                bool moving = _ProxyOn > 0.5;
                half4 nowTint = moving && _ProxyUseC.z > 0.5 ? (half4)SourceProxyRow(14) : half4(_RefractTint.rgb, _RefractAmount);
                half4 nowColor = moving && _ProxyUseB.x > 0.5 ? (half4)SourceProxyRow(8) : half4(_Color.rgb, _Alpha * _Color.a);

                float2 uvA0, uvA1;
                float blendA;
                FlipbookUvPair(i.uvNormals.xy, _BumpAnimation, _BumpMap_TexelSize.xy, uvA0, uvA1, blendA);
                half3 flowNormal = UnpackScaleNormal(tex2D(_BumpMap, uvA0), _BumpScale);
                if (blendA > 0.001)
                    flowNormal = normalize(lerp(flowNormal, UnpackScaleNormal(tex2D(_BumpMap, uvA1), _BumpScale), blendA));
                if (_HasDetailNormal > 0.5)
                {
                    float2 uvB = FlipbookUv(i.uvNormals.zw, _DetailNormalAnimation, _DetailNormalMap_TexelSize.xy);
                    half3 normalB = UnpackScaleNormal(tex2D(_DetailNormalMap, uvB), _DetailNormalScale);
                    flowNormal = BlendNormals(flowNormal, normalB);
                }

                // DuDv flow (Source UV88 $dudvmap / water $bumpmap): the texture stores signed screen-space
                // offsets biased to 0.5, so it shifts the refraction directly instead of acting as a normal.
                float2 duDv = 0.0;
                if (_HasDuDv > 0.5)
                {
                    float2 uvD0, uvD1;
                    float blendD;
                    FlipbookUvPair(i.uvDuDv, _DuDvAnimation, _DuDvMap_TexelSize.xy, uvD0, uvD1, blendD);
                    half2 packedDuDv = tex2D(_DuDvMap, uvD0).rg;
                    if (blendD > 0.001)
                        packedDuDv = lerp(packedDuDv, tex2D(_DuDvMap, uvD1).rg, blendD);
                    duDv = (packedDuDv * 255.0 - 128.0) / 127.0;
                    flowNormal = normalize(half3(flowNormal.xy + duDv * (_DuDvStrength * 4.0), flowNormal.z));
                }

                float2 screenUv = i.grabPos.xy / i.grabPos.w;
                screenUv = saturate(screenUv + flowNormal.xy * (nowTint.a * _RefractDistortionScale * 0.01) +
                    duDv * (_DuDvStrength * nowTint.a));

                half3 refracted = GrabScene(screenUv);
                if (_BlurAmount > 0.001)
                {
                    float2 blur = _SourceGrabTexture_TexelSize.xy * min(_BlurAmount, 2.0);
                    refracted = (refracted * 4.0 + GrabScene(saturate(screenUv + float2(blur.x, 0))) +
                        GrabScene(saturate(screenUv - float2(blur.x, 0))) +
                        GrabScene(saturate(screenUv + float2(0, blur.y))) +
                        GrabScene(saturate(screenUv - float2(0, blur.y)))) * 0.125;
                }

                // Source Refract samples $refracttinttexture with the normal map's (scrolling) UVs.
                float2 tintUv = _RefractTintUsesBumpUv > 0.5 ? i.uvNormals.xy : i.uvTint.xy;
                if (_RefractTintDistortionEnabled > 0.5 && _RefractTintDistortionStrength > 0.0)
                {
                    half2 tintDistortion = tex2D(_RefractTintDistortionMap, i.uvTint.zw).rg * 2.0 - 1.0;
                    tintUv += tintDistortion * _RefractTintDistortionStrength;
                }
                float2 tintUv0, tintUv1;
                float tintBlend;
                FlipbookUvPair(tintUv, _RefractTintAnimation, _RefractTintTexture_TexelSize.xy, tintUv0, tintUv1, tintBlend);
                half3 tintTexture = tex2D(_RefractTintTexture, tintUv0).rgb;
                if (tintBlend > 0.001)
                    tintTexture = lerp(tintTexture, tex2D(_RefractTintTexture, tintUv1).rgb, tintBlend);
                // Source: refractTint = 2 * $refracttint * tintTexture (the 2x only when a tint texture is set).
                half3 finalColor = refracted * tintTexture * _RefractTintTextureScale * nowTint.rgb * nowColor.rgb;

                half3 worldNormal = normalize(i.worldTangent * flowNormal.x +
                    i.worldBitangent * flowNormal.y + i.worldNormal * flowNormal.z);
                half3 viewDirection = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                half facing = saturate(dot(worldNormal, viewDirection));

                bool useEdge = _GlassEdgeStrength > 0.001;
                bool useEnv = _EnvMapEnabled > 0.5;
                bool useGlow = dot(_CoreGlowColor.rgb, half3(1.0, 1.0, 1.0)) > 0.0001;

                // What is seen THROUGH the glass was already fogged (and darkened by SFM AO) before it was
                // grabbed. The light the glass adds itself - core glow, edge glow and reflections - is fogged
                // here by the distance to the glass. Skipped entirely when none of those are on.
                half4 glassFog = half4(0.0, 0.0, 0.0, 0.0);
                if (_SFMFogReceive > 0.5 && (useEdge || useEnv || useGlow))
                    glassFog = SFMFogAt(i.worldPos);
                half fogKeep = 1.0 - glassFog.a;

                // Core glow: light the glass/liquid gives off itself, so it looks lit from inside from every
                // angle instead of only when something bright happens to be behind it.
                if (useGlow)
                {
                    half tintLuma = dot(tintTexture, half3(0.2126, 0.7152, 0.0722));
                    half pattern = lerp(1.0, tintLuma, _CoreGlowTextureMask);
                    half center = _CoreGlowFalloff > 0.001 ? pow(max(facing, 1e-4), _CoreGlowFalloff) : 1.0;
                    finalColor += _CoreGlowColor.rgb * pattern * center * fogKeep;
                }

                if (useEdge)
                {
                    half edgeFresnel = pow(max(1.0 - facing, 1e-4), max(_GlassFresnelPower, 0.1));
                    finalColor += _GlassEdgeTint.rgb * edgeFresnel * _GlassEdgeStrength * fogKeep;
                }

                if (useEnv)
                {
                    half3 reflectionDirection = reflect(-viewDirection, worldNormal);
                    half3 reflectionSample = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflectionDirection),
                        unity_SpecCube0_HDR);
                    reflectionSample = lerp(reflectionSample, reflectionSample * reflectionSample,
                        saturate(_EnvMapContrast));
                    half reflectionGray = dot(reflectionSample, half3(0.2126, 0.7152, 0.0722));
                    reflectionSample = lerp(reflectionGray.xxx, reflectionSample, saturate(_EnvMapSaturation));
                    half oneMinus = 1.0 - facing;
                    half oneMinus2 = oneMinus * oneMinus;
                    half fresnel = oneMinus2 * oneMinus2 * oneMinus;
                    half reflectionWeight = lerp(fresnel, 1.0, saturate(_FresnelReflection));
                    half3 glassReflection = lerp(reflectionSample * _EnvMapTint.rgb, glassFog.rgb, glassFog.a);
                    finalColor = lerp(finalColor, glassReflection, reflectionWeight);
                }
                return half4(finalColor, nowColor.a);
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "SourceVMTUnity2022.Editor.SourceMaterialStudioGUI_SFMStyle"
}
