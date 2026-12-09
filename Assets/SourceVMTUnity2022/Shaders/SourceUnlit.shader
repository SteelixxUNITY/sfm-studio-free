Shader "Source/UnlitGeneric"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Texture", 2D) = "white" {}
        [MainColor] _Color ("Base Tint", Color) = (1,1,1,1)
        _BaseAnimation ("Base Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        [HideInInspector] _FlipbookEnabled ("Enable Flipbook Animation", Float) = 0
        [HideInInspector] _AnimationSpeed ("Flipbook Playback Speed", Float) = 1
        _SelfIllumMask ("Self Illumination Mask", 2D) = "white" {}
        _SelfIllumAnimation ("Self Illumination Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _SelfIllumTint ("Self Illumination Tint", Color) = (1,1,1,1)
        _SelfIllumStrength ("Self Illumination Brightness", Range(0,10)) = 1
        _Cutoff ("Alpha Test Reference", Range(0,1)) = 0.5
        [Enum(Opaque,0,AlphaTest,1,Translucent,2,Additive,3)] _Mode ("Blend Mode", Float) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _HasSelfIllumMask ("Has Self Illumination Mask", Float) = 0
        [HideInInspector] _SelfIllum ("Self Illumination", Float) = 0
        [HideInInspector] _VertexColor ("Use Vertex Color", Float) = 0
        [HideInInspector] _VertexAlpha ("Use Vertex Alpha", Float) = 0
        [HideInInspector] _BaseFlipbookBlend ("Blend Base Flipbook Frames", Float) = 1
        [HideInInspector] _BaseTextureWhite ("Force Base Texture RGB White", Float) = 0
        [HideInInspector] _BaseAnimationPlayback ("Base Animation Playback", Float) = 0
        [HideInInspector] _BaseAnimationStartFrame ("Base Animation Start Frame", Float) = 0
        [HideInInspector] _SFMFogReceive ("Receive SFM Fog When Transparent", Float) = 1
        [HideInInspector] _SFMDepthWrite ("Write Depth For SFM Fog and AO", Float) = 0
        [HideInInspector] _SFMStencil ("SFM Fog / AO Exclusion (0 = none, 32 = no fog, 96 = no fog or AO)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="Unlit" }
        LOD 100
        Pass
        {
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            // Lets a material opt out of the SFM Fog (bit 32) or the SFM Fog and AO (bits 32 + 64) quads.
            Stencil
            {
                Ref [_SFMStencil]
                WriteMask 96
                Comp Always
                Pass Replace
            }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "SFMFog.cginc"

            half _SFMFogReceive;
            half _SFMStencil;
            sampler2D _MainTex;
            sampler2D _SelfIllumMask;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float4 _SelfIllumMask_TexelSize;
            fixed4 _Color;
            fixed4 _SelfIllumTint;
            half _Cutoff;
            half _Mode;
            half _HasSelfIllumMask;
            half _SelfIllum;
            half _SelfIllumStrength;
            half _VertexColor;
            half _VertexAlpha;
            half _BaseFlipbookBlend;
            half _BaseTextureWhite;
            half _BaseAnimationPlayback;
            half _BaseAnimationStartFrame;
            half _AnimationSpeed;
            half _FlipbookEnabled;
            half4 _BaseAnimation;
            half4 _SelfIllumAnimation;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 worldPos : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float SourceUnlitFlipbookFrame(float frameStep, float frameCount)
            {
                float firstFrame = fmod(floor(_BaseAnimationStartFrame + 0.5), frameCount);
                if (_BaseAnimationPlayback < 0.5)
                    return fmod(firstFrame + frameStep, frameCount);
                if (_BaseAnimationPlayback < 1.5)
                {
                    float period = max(1.0, frameCount * 2.0 - 2.0);
                    float sequenceFrame = fmod(firstFrame + frameStep, period);
                    return sequenceFrame < frameCount ? sequenceFrame : period - sequenceFrame;
                }
                return min(firstFrame + frameStep, frameCount - 1.0);
            }

            float2 SourceUnlitFlipbookUv(float2 uv, float frame, float frameCount,
                float columns, float rows, float2 texelSize)
            {
                uv = frac(uv);
                frame = fmod(frame, frameCount);
                float2 tileSize = float2(1.0 / columns, 1.0 / rows);
                float2 tile = float2(fmod(frame, columns), floor(frame / columns));
                float2 inset = min(texelSize * 0.5, tileSize * 0.49);
                return tile * tileSize + clamp(uv * tileSize, inset, tileSize - inset);
            }

            void SourceUnlitFlipbookUvPair(float2 uv, half4 animation, float2 texelSize,
                out float2 currentUv, out float2 nextUv, out half blend)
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
                float currentFrame = SourceUnlitFlipbookFrame(currentStep, frameCount);
                float nextFrame = SourceUnlitFlipbookFrame(currentStep + 1.0, frameCount);
                blend = animation.w > 0.0 && _AnimationSpeed > 0.0 ? frac(framePosition) : 0.0;
                currentUv = SourceUnlitFlipbookUv(uv, currentFrame, frameCount,
                    columns, rows, texelSize);
                nextUv = SourceUnlitFlipbookUv(uv, nextFrame, frameCount,
                    columns, rows, texelSize);
            }

            float2 SourceUnlitMaskUv(float2 uv, half4 animation, float2 texelSize)
            {
                if (_FlipbookEnabled <= 0.5) return uv;
                float frameCount = max(1.0, floor(animation.x + 0.5));
                float columns = max(1.0, floor(animation.y + 0.5));
                float rows = max(1.0, floor(animation.z + 0.5));
                if (frameCount <= 1.0) return uv;
                float frame = animation.w > 0.0
                    ? fmod(floor(_Time.y * animation.w * max(_AnimationSpeed, 0.0)), frameCount)
                    : 0.0;
                return SourceUnlitFlipbookUv(uv, frame, frameCount, columns, rows, texelSize);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 baseUv, nextBaseUv;
                half baseFrameBlend;
                SourceUnlitFlipbookUvPair(i.uv, _BaseAnimation, _MainTex_TexelSize.xy,
                    baseUv, nextBaseUv, baseFrameBlend);
                fixed4 baseSample = tex2D(_MainTex, baseUv);
                if (_BaseFlipbookBlend > 0.5 && baseFrameBlend > 0.0)
                    baseSample = lerp(baseSample, tex2D(_MainTex, nextBaseUv), baseFrameBlend);
                if (_BaseTextureWhite > 0.5)
                    baseSample.rgb = 1.0;
                fixed4 color = baseSample * _Color;
                color.rgb *= lerp(1.0, i.color.rgb, saturate(_VertexColor));
                color.a *= lerp(1.0, i.color.a, saturate(_VertexAlpha));
                if (_Mode > 0.5 && _Mode < 1.5) clip(color.a - _Cutoff);

                half illumMask = _HasSelfIllumMask > 0.5
                    ? tex2D(_SelfIllumMask, SourceUnlitMaskUv(i.uv, _SelfIllumAnimation, _SelfIllumMask_TexelSize.xy)).r
                    : baseSample.a;
                color.rgb += color.rgb * _SelfIllumTint.rgb * illumMask * _SelfIllum * _SelfIllumStrength;

                // Transparent surfaces draw after the SFM fog quad, so they fog themselves here.
                if (_Mode > 1.5 && _SFMFogReceive > 0.5 && _SFMStencil < 16.0)
                {
                    half4 fog = SFMFogAt(i.worldPos);
                    color.rgb = _Mode > 2.5 ? color.rgb * (1.0 - fog.a) : lerp(color.rgb, fog.rgb, fog.a);
                }
                return color;
            }
            ENDCG
        }

        // Optional depth-only pass so solid unlit surfaces show up in the camera depth texture that
        // SFM Fog and SFM AO read. It is off unless "_SFMDepthWrite" is enabled on the material, and
        // it never draws into real shadow maps, so unlit surfaces still do not cast shadows.
        Pass
        {
            Name "SFMDEPTH"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            half _Cutoff;
            half _Mode;
            half _SFMDepthWrite;

            struct appdataDepth
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2fDepth
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2fDepth vertDepth(appdataDepth v)
            {
                v2fDepth o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fDepth, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);

                // Shadow-map renders set a light bias and use the light's projection; the camera
                // depth texture uses zero bias and the camera's own projection.
                bool noBias = dot(abs(unity_LightShadowBias), float4(1.0, 1.0, 1.0, 1.0)) < 1e-6;
                bool cameraProjection = abs(UNITY_MATRIX_P._m00 - unity_CameraProjection._m00) < 1e-4 &&
                                        abs(abs(UNITY_MATRIX_P._m11) - abs(unity_CameraProjection._m11)) < 1e-4;
                bool solid = _Mode < 1.5;
                if (_SFMDepthWrite > 0.5 && solid && noBias && cameraProjection)
                    o.pos = UnityObjectToClipPos(v.vertex);
                else
                    o.pos = float4(2.0, 2.0, 2.0, 1.0); // outside the clip volume: nothing is drawn
                return o;
            }

            fixed4 fragDepth(v2fDepth i) : SV_Target
            {
                if (_Mode > 0.5 && _Mode < 1.5)
                    clip(tex2D(_MainTex, i.uv).a * _Color.a - _Cutoff);
                return 0;
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "SourceVMTUnity2022.Editor.SourceMaterialStudioGUI_SFMStyle"
}
