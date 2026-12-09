// Unity port of Source Engine's SpriteCard particle shader.
// Billboards are expanded in the vertex shader from the particle center like Source does, so a
// single mesh works for every camera. Vertex data is written by SourceParticleMeshBuilder.
Shader "Source/SpriteCard"
{
    Properties
    {
        [Header(Textures)]
        [NoScaleOffset] _MainTex ("$basetexture", 2D) = "white" {}
        [NoScaleOffset] _BaseTexture2 ("$basetexture2 (for $addbasetexture2)", 2D) = "black" {}
        [NoScaleOffset] _RampTexture ("$ramptexture", 2D) = "white" {}
        [Toggle] _UseRamp ("Use $ramptexture", Float) = 0
        [Enum(Normal,0,Rotate 90,1,Rotate 180,2,Rotate 270,3)] _TextureRotation ("Texture Orientation", Float) = 0
        [Enum(Auto,0,Source Texel Size,1,Stretch Along Rope,2,Repeat Every N Units,3)] _RopeTextureMode ("Rope Texture Mapping", Float) = 0
        _RopeRepeatUnits ("Rope Texture Repeat (Source units)", Float) = 100

        [Header(Color)]
        _Color ("Tint (Unity extra)", Color) = (1,1,1,1)
        _OverbrightFactor ("$overbrightfactor", Float) = 1
        _AddSelf ("$addself", Float) = 0
        [Toggle] _AddSelfAccurate ("$addself: Source-accurate (transparent texels never glow)", Float) = 0
        _AddBaseTexture2 ("$addbasetexture2", Float) = 0
        [Toggle] _ExtractGreenAlpha ("$extractgreenalpha", Float) = 0
        [Toggle] _Mod2x ("$mod2x", Float) = 0
        [Toggle] _AllowHDR ("Allow HDR (off = clamp like Source)", Float) = 0

        [Header(Sprite Sheet)]
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        [Toggle] _MaxLumFrameBlend1 ("$maxlumframeblend1", Float) = 0
        [Toggle(_DUALSEQUENCE)] _DualSequence ("$dualsequence", Float) = 0
        [Enum(Average,0,AlphaFromFirst,1,FirstOverSecond,2)] _SequenceBlendMode ("$sequence_blend_mode", Float) = 0
        [Toggle] _MaxLumFrameBlend2 ("$maxlumframeblend2", Float) = 0

        [Header(Depth and Size)]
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

        [Header(Blending)]
        [Enum(Translucent,0,Additive,1,AddOverBlend,2,Premultiplied,3,Mod2x,4,Opaque,5)] _BlendMode ("Source Blend Mode", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(Off,0,On,1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test ($ignorez = Always)", Float) = 4

        [HideInInspector] _SourceUnitScale ("Unity meters per Source unit", Float) = 0.01
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        LOD 100

        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma shader_feature_local _DEPTHBLEND
            #pragma shader_feature_local _DUALSEQUENCE
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BaseTexture2;
            sampler2D _RampTexture;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 _Color;
            float _UseRamp;
            float _OverbrightFactor;
            float _AllowHDR;
            float _AddSelf;
            float _AddSelfAccurate;
            float _AddBaseTexture2;
            float _ExtractGreenAlpha;
            float _Mod2x;
            float _BlendFrames;
            float _MaxLumFrameBlend1;
            float _MaxLumFrameBlend2;
            float _SequenceBlendMode;
            float _DepthBlendScale;
            float _InverseDepthBlend;
            float _MinSize;
            float _MaxSize;
            float _StartFadeSize;
            float _EndFadeSize;
            float _MaxDistance;
            float _FarFadeInterval;
            float _NoFog;
            float _BlendMode;
            float _SrcBlend;
            float _SourceUnitScale;

            struct appdata
            {
                float3 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 uv3 : TEXCOORD3;
                float4 uv4 : TEXCOORD4;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 uvSeq2 : TEXCOORD1;
                float2 blend : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                UNITY_FOG_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex, 1.0)).xyz;
                float2 corner = v.uv2.xy;
                float mode = v.uv2.z;
                float radius = v.uv3.x;
                float rotation = v.uv3.y;
                float alphaScale = 1.0;
                float3 cameraPos = _WorldSpaceCameraPos;
                float3 viewForward = -UNITY_MATRIX_V[2].xyz;

                if (mode < 1.5)
                {
                    // SpriteCard screen-size clamp ($minsize/$maxsize) and fade ($startfadesize/$endfadesize).
                    float depth = max(1e-4, dot(world - cameraPos, viewForward));
                    float sizeFactor = radius / depth;
                    float maxSize = _MaxSize > 0.0 ? _MaxSize : 1e6;
                    float clampedSize = clamp(sizeFactor, _MinSize, maxSize);
                    radius *= clampedSize / max(sizeFactor, 1e-8);
                    if (_EndFadeSize > _StartFadeSize)
                        alphaScale *= saturate((_EndFadeSize - sizeFactor) / (_EndFadeSize - _StartFadeSize));

                    float s, c;
                    sincos(rotation, s, c);
                    float2 rc = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
                    float3 right;
                    float3 up;
                    if (mode < 0.5)
                    {
                        right = UNITY_MATRIX_V[0].xyz;
                        up = UNITY_MATRIX_V[1].xyz;
                    }
                    else
                    {
                        // Orientation 1: rotate around the world up axis (Source Z) to face the camera.
                        up = float3(0, 1, 0);
                        float3 toCamera = cameraPos - world;
                        toCamera.y = 0;
                        float len = length(toCamera);
                        toCamera = len > 1e-5 ? toCamera / len : -viewForward;
                        right = normalize(cross(toCamera, up));
                    }
                    world += (right * rc.x + up * rc.y) * radius;
                }
                else if (mode > 2.5)
                {
                    // Trails and ropes: camera-facing ribbon around the segment tangent.
                    float3 tangent = v.uv4.xyz;
                    float3 toCamera = normalize(cameraPos - world);
                    float3 side = cross(tangent, toCamera);
                    float len = length(side);
                    side = len > 1e-5 ? side / len : UNITY_MATRIX_V[0].xyz;
                    world += side * corner.x * radius;
                }

                float unitScale = max(_SourceUnitScale, 1e-6);
                if (_FarFadeInterval > 0.0)
                {
                    float distanceSource = distance(world, cameraPos) / unitScale;
                    alphaScale *= saturate((_MaxDistance - distanceSource) / _FarFadeInterval);
                }

                o.pos = UnityWorldToClipPos(world);
                half4 color = v.color;   // Source tint stays gamma: the fragment does Source's maths in gamma
                color.a *= alphaScale;
                o.color = color;
                o.uv = v.uv0;
                o.uvSeq2 = v.uv1;
                o.blend = float2(v.uv2.w, v.uv3.z);
                o.screenPos = ComputeScreenPos(o.pos);
                o.screenPos.z = -mul(UNITY_MATRIX_V, float4(world, 1.0)).z;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float Luminance601(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

            float4 SampleSequence(float4 uv, float blend, float maxLum)
            {
                float4 t0 = tex2D(_MainTex, uv.xy);
                float4 t1 = tex2D(_MainTex, uv.zw);
                float b = _BlendFrames > 0.5 ? blend : 0.0;
                float4 result = lerp(t0, t1, b);
                if (maxLum > 0.5)
                {
                    float l0 = Luminance601(t0.rgb * (1.0 - b));
                    float l1 = Luminance601(t1.rgb * b);
                    result = l0 > l1 ? t0 : t1;
                }
                return result;
            }

            // Source shades particles in GAMMA space. In a Linear project the SpriteCard maths (premultiply, $addself,
            // overbright) is done on gamma values and converted once at the end; doing it on linear values makes every
            // half-transparent texel ~2x too bright (soft fireballs turn into solid white blobs).
            half3 SrcGamma(half3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                return c;
                #else
                return pow(max(c, 0.0), 1.0 / 2.2);
                #endif
            }

            half3 SrcLinear(half3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                return c;
                #else
                return pow(max(c, 0.0), 2.2);
                #endif
            }

            half4 frag(v2f i) : SV_Target
            {
                float4 base = SampleSequence(i.uv, i.blend.x, _MaxLumFrameBlend1);
                base.rgb = SrcGamma(base.rgb);
                if (_ExtractGreenAlpha > 0.5)
                    base = float4(base.ggg, base.a);

                #ifdef _DUALSEQUENCE
                float4 second = SampleSequence(i.uvSeq2, i.blend.y, _MaxLumFrameBlend2);
                second.rgb = SrcGamma(second.rgb);
                if (_ExtractGreenAlpha > 0.5)
                    second = float4(second.ggg, second.a);
                if (_SequenceBlendMode < 0.5)
                    base = 0.5 * (base + second);
                else if (_SequenceBlendMode < 1.5)
                    base.rgb = second.rgb;
                else
                    base.rgb = lerp(second.rgb, base.rgb, base.a);
                #endif

                if (_UseRamp > 0.5) base.rgb = SrcGamma(tex2D(_RampTexture, float2(saturate(base.r), 0.5)).rgb);

                half4 color = base * i.color * half4(SrcGamma(_Color.rgb), _Color.a);
                bool premultiplied = _SrcBlend < 1.5;

                if (_AddBaseTexture2 > 0.0)
                {
                    color.rgb *= color.a;
                    color.rgb += _AddBaseTexture2 * i.color.a * SrcGamma(tex2D(_BaseTexture2, i.uv.xy).rgb);
                }
                else if (_AddSelf > 0.0)
                {
                    half3 straight = color.rgb;
                    if (_AddSelfAccurate > 0.5)
                    {
                        color.rgb = straight * color.a;
                        color.rgb += _AddSelf * i.color.a * color.rgb;
                    }
                    else color.rgb = straight * color.a + _AddSelf * straight * i.color.a;
                }

                color.rgb *= _OverbrightFactor;

                #ifdef _DEPTHBLEND
                float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos)));
                float fade = saturate((sceneDepth - i.screenPos.z) / max(1e-5, _DepthBlendScale * max(_SourceUnitScale, 1e-6)));
                if (_InverseDepthBlend > 0.5) fade = 1.0 - fade;
                color.a *= fade;
                if (premultiplied) color.rgb *= fade;
                #endif

                if (_Mod2x > 0.5)
                {
                    half3 modulate = lerp(half3(0.5, 0.5, 0.5), saturate(color.rgb), saturate(color.a));   // Source clamps to LDR: mod2x can at most double the scene
                    #ifndef UNITY_COLORSPACE_GAMMA
                    modulate = 0.5 * pow(max(2.0 * modulate, 0.0), 2.2);
                    #endif
                    color = half4(modulate, 1.0);
                    if (_NoFog < 0.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0.5, 0.5, 0.5, 0.5)); }
                    return color;
                }

                if (_AllowHDR < 0.5) color = saturate(color);   // Source renders particles in LDR
                color.rgb = SrcLinear(color.rgb);
                if (_NoFog < 0.5)
                {
                    if (_BlendMode > 0.5 && _BlendMode < 3.5)
                    {
                        UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0, 0, 0, 0));
                    }
                    else
                    {
                        UNITY_APPLY_FOG(i.fogCoord, color);
                    }
                }
                return color;
            }
            ENDCG
        }
    }

    FallBack Off
    CustomEditor "MdlUnityImporter.SourceSpriteCardShaderGUI"
}
