// Source "Water" (and puddles drawn with it), like SFM / Source draws expensive water:
//  - refraction of what is under the surface, tinted by $refracttint and faded into $fogcolor by how much water
//    the view ray crosses ($fogstart .. $fogend), so deep water goes murky and shallow water stays clear
//  - fresnel reflection of $envmap / the map's env_cubemap probes (or a reflection probe), tinted by $reflecttint
//  - two scrolling layers of the animated $normalmap ($bumpframe flipbook), so the surface always moves
//  - a soft shoreline where the water meets the ground, and a sun glint
// One named GrabPass is shared by every water surface in a frame. Works in VRChat worlds (PC) and in SFM Studio.
// Without a depth texture (no shadowed directional light in VRChat) the fog falls back to a fixed amount.
Shader "Source/Water"
{
    Properties
    {
        _BumpMap ("Normal Map ($normalmap)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 3)) = 1
        _BumpAnimation ("Normal Flipbook: Frames, Columns, Rows, FPS", Vector) = (1,1,1,0)
        _BumpScrollVector ("Layer 1 Scroll XY (UV/s)", Vector) = (0.012, 0.006, 0, 0)
        _DetailNormalScrollVector ("Layer 2 Scroll XY (UV/s)", Vector) = (-0.008, 0.011, 0, 0)
        _DetailNormalTiling ("Layer 2 Tiling", Range(0.1, 4)) = 1.37
        _DuDvMap ("DuDv Flow Map (no normal map)", 2D) = "gray" {}
        [HideInInspector] _HasDuDv ("Use DuDv", Float) = 0

        _RefractTint ("Refraction Tint ($refracttint)", Color) = (1,1,1,1)
        _RefractAmount ("Refraction Amount ($refractamount)", Range(0, 1)) = 0.5
        _ReflectTint ("Reflection Tint ($reflecttint)", Color) = (1,1,1,1)
        _ReflectAmount ("Reflection Distortion ($reflectamount)", Range(0, 1)) = 0.5
        _ReflectStrength ("Reflection Strength", Range(0, 2)) = 1
        _FresnelPower ("Fresnel Power", Range(1, 10)) = 5
        _MinReflect ("Reflection Head-On", Range(0, 1)) = 0.04
        [NoScaleOffset] _EnvCube ("Cubemap ($envmap)", Cube) = "" {}
        [HideInInspector] _HasEnvCube ("Has Cubemap", Float) = 0

        _FogColor ("Water Fog Colour ($fogcolor)", Color) = (0.12, 0.16, 0.14, 1)
        _FogStart ("Fog Start (m)", Float) = 0
        _FogEnd ("Fog End (m)", Float) = 4
        _FogFallback ("Fog Without Depth Texture", Range(0, 1)) = 0.35
        _ShoreSoftness ("Shoreline Softness (m)", Range(0.001, 1)) = 0.08

        _SunGlint ("Sun Glint", Range(0, 4)) = 1
        _SunGlintPower ("Sun Glint Sharpness", Range(16, 2048)) = 400
        [Toggle] _Cheap ("Cheap Water ($forcecheap: no refraction)", Float) = 0
        _CheapOpacity ("Cheap Water Opacity", Range(0, 1)) = 0.85
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull (Off = visible from below)", Float) = 0
        [HideInInspector] _SFMFogReceive ("Receive SFM Fog", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Transparent" }
        LOD 200

        GrabPass { "_SourceWaterGrab" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "UnityStandardUtils.cginc"
            #include "SFMFog.cginc"

            sampler2D _BumpMap, _DuDvMap, _SourceWaterGrab;
            float4 _BumpMap_ST, _SourceWaterGrab_TexelSize;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            UNITY_DECLARE_TEXCUBE(_EnvCube);
            float4 _BumpAnimation, _BumpScrollVector, _DetailNormalScrollVector;
            half _BumpScale, _DetailNormalTiling, _HasDuDv;
            fixed4 _RefractTint, _ReflectTint, _FogColor, _LightColor0;
            half _RefractAmount, _ReflectAmount, _ReflectStrength, _FresnelPower, _MinReflect, _HasEnvCube;
            float _FogStart, _FogEnd;
            half _FogFallback, _ShoreSoftness, _SunGlint, _SunGlintPower, _Cheap, _CheapOpacity, _SFMFogReceive;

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
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 grab : TEXCOORD1;
                float4 screen : TEXCOORD2;
                float3 worldPos : TEXCOORD3;
                half3 tspace0 : TEXCOORD4;
                half3 tspace1 : TEXCOORD5;
                half3 tspace2 : TEXCOORD6;
                UNITY_FOG_COORDS(7)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _BumpMap);
                o.grab = ComputeGrabScreenPos(o.pos);
                o.screen = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 n = UnityObjectToWorldNormal(v.normal);
                // BSP faces have no tangents: build them from the world (water is almost always flat).
                half3 t = length(v.tangent.xyz) > 0.01 ? UnityObjectToWorldDir(v.tangent.xyz) : normalize(cross(n, abs(n.y) < 0.99 ? half3(0, 1, 0) : half3(1, 0, 0)));
                half sign = v.tangent.w < 0 ? -1 : 1;
                half3 b = cross(n, t) * sign * unity_WorldTransformParams.w;
                o.tspace0 = half3(t.x, b.x, n.x);
                o.tspace1 = half3(t.y, b.y, n.y);
                o.tspace2 = half3(t.z, b.z, n.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // $bumpframe: the normal map is a flipbook; frames are blended so the motion stays smooth.
            half3 SampleNormal(float2 uv)
            {
                float frames = max(1.0, _BumpAnimation.x);
                if (frames < 1.5 || _BumpAnimation.w <= 0.0)
                    return UnpackNormal(tex2D(_BumpMap, uv));
                float cols = max(1.0, _BumpAnimation.y), rows = max(1.0, _BumpAnimation.z);
                float t = _Time.y * _BumpAnimation.w;
                float f0 = fmod(floor(t), frames), f1 = fmod(f0 + 1.0, frames);
                float2 cell = 1.0 / float2(cols, rows);
                float2 local = frac(uv) * cell;
                float2 uv0 = local + float2(fmod(f0, cols), rows - 1.0 - floor(f0 / cols)) * cell;
                float2 uv1 = local + float2(fmod(f1, cols), rows - 1.0 - floor(f1 / cols)) * cell;
                half3 a = UnpackNormal(tex2Dgrad(_BumpMap, uv0, ddx(uv) * cell, ddy(uv) * cell));
                half3 b = UnpackNormal(tex2Dgrad(_BumpMap, uv1, ddx(uv) * cell, ddy(uv) * cell));
                return normalize(lerp(a, b, frac(t)));
            }

            fixed4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                float2 uv1 = i.uv + _Time.y * _BumpScrollVector.xy;
                float2 uv2 = i.uv * _DetailNormalTiling + _Time.y * _DetailNormalScrollVector.xy;
                half3 tn;
                if (_HasDuDv > 0.5)
                {
                    half2 d = (tex2D(_DuDvMap, uv1).rg + tex2D(_DuDvMap, uv2).rg) - 1.0;
                    tn = normalize(half3(d * 2.0, 1.0));
                }
                else
                {
                    tn = BlendNormals(SampleNormal(uv1), SampleNormal(uv2));
                }
                tn.xy *= _BumpScale;
                tn = normalize(tn);
                half3 n = normalize(half3(dot(i.tspace0, tn), dot(i.tspace1, tn), dot(i.tspace2, tn)));
                if (facing < 0) n = -n; // seen from under the surface

                float3 viewVec = _WorldSpaceCameraPos - i.worldPos;
                float viewDist = length(viewVec);
                half3 v = viewVec / max(viewDist, 1e-4);
                half nv = saturate(dot(n, v));

                // ---------------------------------------------------------------- how much water is behind this pixel
                float surfaceDepth = i.screen.z;
                float2 screenUv = i.screen.xy / i.screen.w;
                float rawScene = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, screenUv);
                float sceneDepth = LinearEyeDepth(rawScene);
                float thickness = sceneDepth - surfaceDepth;
                bool hasDepth = thickness > -0.01 && rawScene > 0.0 && rawScene < 1.0;
                // depth is along the view axis; water fog follows the view ray through the water
                float rayScale = viewDist / max(surfaceDepth, 1e-4);
                float waterPath = max(thickness, 0.0) * rayScale;

                // ---------------------------------------------------------------- refraction
                float2 offset = tn.xy * _RefractAmount * 0.08 / max(1.0, surfaceDepth * 0.15);
                float2 grabUv = i.grab.xy / i.grab.w;
                float2 refrUv = grabUv + offset;
                if (hasDepth)
                {
                    // Never pull in things that are in front of the water (a leg standing in it stays sharp).
                    float offsetDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, screenUv + offset));
                    if (offsetDepth < surfaceDepth) refrUv = grabUv;
                    else waterPath = max(offsetDepth - surfaceDepth, 0.0) * rayScale;
                }
                half3 refracted = tex2D(_SourceWaterGrab, refrUv).rgb * _RefractTint.rgb;
                float fog = hasDepth ? saturate((waterPath - _FogStart) / max(_FogEnd - _FogStart, 0.01)) : _FogFallback;
                if (facing < 0) fog = 0; // from below, the fog already is the space around the camera
                half3 under = lerp(refracted, _FogColor.rgb, fog * _FogColor.a);

                // ---------------------------------------------------------------- reflection
                half3 reflDir = reflect(-v, normalize(lerp(half3(i.tspace0.z, i.tspace1.z, i.tspace2.z), n, _ReflectAmount)));
                half3 reflection;
                // SFM Studio's cubemap strips are in Source axes (like Source/SourceGeneric samples them).
                if (_HasEnvCube > 0.5) reflection = UNITY_SAMPLE_TEXCUBE(_EnvCube, half3(reflDir.z, -reflDir.x, reflDir.y)).rgb;
                else reflection = DecodeHDR(UNITY_SAMPLE_TEXCUBE(unity_SpecCube0, reflDir), unity_SpecCube0_HDR);
                reflection *= _ReflectTint.rgb * _ReflectStrength;
                half fresnel = _MinReflect + (1.0 - _MinReflect) * pow(1.0 - nv, _FresnelPower);
                if (facing < 0) fresnel *= 0.25;

                // ---------------------------------------------------------------- sun glint
                half3 l = normalize(_WorldSpaceLightPos0.xyz + half3(0, 1e-5, 0));
                half3 h = normalize(l + v);
                half glint = pow(saturate(dot(n, h)), _SunGlintPower) * _SunGlint * (_WorldSpaceLightPos0.w < 0.5 ? 1.0 : 0.0);

                half3 color;
                half alpha;
                if (_Cheap > 0.5)
                {
                    color = lerp(_FogColor.rgb * _RefractTint.rgb, reflection, fresnel) + _LightColor0.rgb * glint;
                    alpha = lerp(_CheapOpacity, 1.0, fresnel);
                }
                else
                {
                    color = lerp(under, reflection, fresnel) + _LightColor0.rgb * glint;
                    alpha = 1.0;
                }
                // soft shoreline: the water thins out where it meets the ground
                if (hasDepth) alpha *= saturate(max(thickness, 0.0) / _ShoreSoftness);

                fixed4 result = fixed4(color, alpha);
                if (_SFMFogReceive > 0.5)
                {
                    half4 f = SFMFogAt(i.worldPos);
                    result.rgb = lerp(result.rgb, f.rgb, f.a);
                }
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceWaterShaderGUI"
}
