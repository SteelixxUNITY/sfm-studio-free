// "Source/BSP World" for the map of an imported SFM session: the same baked map, plus the session's own lights
// (spot lights with a SourceSfmLight), added on top like Source's projected lights. A separate shader, so normal
// maps and VRChat worlds do not pay an extra pass per light.
Shader "Source/BSP World (SFM Lights)"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Texture ($basetexture)", 2D) = "white" {}
        [MainColor] _Color ("Tint ($color)", Color) = (1,1,1,1)
        _MainTex2 ("Blend Texture ($basetexture2)", 2D) = "white" {}
        _Color2 ("Blend Tint", Color) = (1,1,1,1)
        _BlendModulate ("Blend Modulate ($blendmodulatetexture)", 2D) = "black" {}
        // Source texture transforms ($basetexturetransform ...), rows of a 2x3 matrix on Source (s, t).
        [HideInInspector] _MainTexXformS ("Base Transform S", Vector) = (1,0,0,0)
        [HideInInspector] _MainTexXformT ("Base Transform T", Vector) = (0,1,0,0)
        [HideInInspector] _MainTex2XformS ("Blend Transform S", Vector) = (1,0,0,0)
        [HideInInspector] _MainTex2XformT ("Blend Transform T", Vector) = (0,1,0,0)
        [HideInInspector] _BlendModulateXformS ("Modulate Transform S", Vector) = (1,0,0,0)
        [HideInInspector] _BlendModulateXformT ("Modulate Transform T", Vector) = (0,1,0,0)
        [Toggle] _HasBlend ("Two-Texture Blend", Float) = 0
        [Toggle] _HasModulate ("Use Blend Modulate", Float) = 0
        [NoScaleOffset] _Lightmap ("Source Lightmap (UV2)", 2D) = "white" {}
        // Wet / shiny surfaces (puddles, tiles, metal): Source LightmappedGeneric $bumpmap + $envmap.
        [Normal] _BumpMap ("Normal Map ($bumpmap)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1
        [Toggle] _HasBump ("Use Normal Map", Float) = 0
        [Toggle] _HasEnvMap ("Reflections ($envmap)", Float) = 0
        _EnvMapTint ("Reflection Tint ($envmaptint)", Color) = (1,1,1,1)
        _EnvMapMask ("Reflection Mask ($envmapmask)", 2D) = "white" {}
        [Enum(Full,0,Mask Texture,1,Base Alpha,2,Normal Alpha,3)] _EnvMaskMode ("Reflection Mask Source", Float) = 0
        _EnvMapContrast ("Reflection Contrast", Range(0, 1)) = 0
        _EnvMapSaturation ("Reflection Saturation", Range(0, 1)) = 1
        _EnvMapFresnel ("Reflection Fresnel ($envmapfresnel)", Range(0, 1)) = 0
        _EnvMapLightScale ("Darken In Shadow ($envmaplightscale)", Range(0, 1)) = 0
        // Props and characters cast real-time sun shadows on the baked world (contact shadows). Only the sun light the
        // lightmap really holds is taken away, so areas already in baked shade never get a second, darker shadow.
        [Toggle] _RealtimeShadows ("Receive Prop / Character Shadows", Float) = 1
        _RealtimeShadowStrength ("Shadow Strength", Range(0, 1)) = 0.85
        [HideInInspector] _SunLightmapColor ("Sun In Lightmap Units (linear)", Vector) = (0,0,0,0)
        // Map Lighting's world brightness / tint, baked by "Make VRChat World Ready" (VRChat strips the script that sets it live).
        [HideInInspector] _WorldGradeBaked ("Baked World Grade", Vector) = (1,1,1,0)
        _LightmapScale ("Lightmap Brightness", Range(0, 4)) = 1
        _SelfIllum ("Self Illumination (base alpha)", Range(0, 1)) = 0
        _Cutoff ("Alpha Test Reference", Range(0,1)) = 0.5
        [Enum(Opaque,0,AlphaTest,1,Translucent,2,Additive,3)] _Mode ("Blend Mode", Float) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _OffsetFactor ("Depth Offset Factor", Float) = 0
        [HideInInspector] _OffsetUnits ("Depth Offset Units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="Unlit" }
        LOD 100

        UsePass "Source/BSP World/FORWARD"
        UsePass "Source/BSP World/SHADOWCASTER"

        Pass
        {
            Name "SFMLIGHT"
            Tags { "LightMode"="ForwardAdd" }
            Cull [_Cull]
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset [_OffsetFactor], [_OffsetUnits]

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "../../SourceVMTUnity2022/Shaders/SfmLights.cginc"
            #include "../../SourceVMTUnity2022/Shaders/SFMFog.cginc"

            sampler2D _MainTex, _MainTex2, _BlendModulate, _BumpMap;
            float4 _MainTex_ST, _MainTex2_ST, _BlendModulate_ST;
            float4 _MainTexXformS, _MainTexXformT, _MainTex2XformS, _MainTex2XformT, _BlendModulateXformS, _BlendModulateXformT;
            fixed4 _Color, _Color2;
            half _HasBlend, _HasModulate, _HasBump, _BumpScale, _Cutoff, _Mode, _SelfIllum;
            SamplerState sfm_linear_clamp_sampler;

            // Our UVs are Source (s, 1 - t): apply the Source matrix in Source space, then flip back.
            float2 SourceTransform(float2 uv, float4 rowS, float4 rowT)
            {
                float2 st = float2(uv.x, 1.0 - uv.y);
                float2 r = float2(dot(rowS.xy, st) + rowS.z, dot(rowT.xy, st) + rowT.z);
                return float2(r.x, 1.0 - r.y);
            }
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 uv2 : TEXCOORD1;
                float4 worldPos : TEXCOORD2;   // w = painted blend
                half3 worldNormal : TEXCOORD3;
                half4 worldTangent : TEXCOORD4;
                UNITY_LIGHTING_COORDS(5, 6)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = float4(TRANSFORM_TEX(SourceTransform(v.uv, _MainTexXformS, _MainTexXformT), _MainTex),
                              TRANSFORM_TEX(SourceTransform(v.uv, _MainTex2XformS, _MainTex2XformT), _MainTex2));
                o.uv2 = float4(0, 0, TRANSFORM_TEX(SourceTransform(v.uv, _BlendModulateXformS, _BlendModulateXformT), _BlendModulate));
                o.worldPos = float4(mul(unity_ObjectToWorld, v.vertex).xyz, v.color.a);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldTangent = half4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                UNITY_TRANSFER_LIGHTING(o, v.uv1);
                #if !defined(SPOT)
                o.pos = float4(0, 0, 0, 0); // only session lights (spots) light the map
                #endif
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                #if !defined(SPOT)
                return 0;
                #else
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 albedo = tex2D(_MainTex, i.uv.xy) * _Color;
                if (_HasBlend > 0.5)
                {
                    fixed4 second = tex2D(_MainTex2, i.uv.zw) * _Color2;
                    half t = i.worldPos.w;
                    if (_HasModulate > 0.5)
                    {
                        // Source: smoothstep(g - r, g + r, alpha) gives the painted blend a textured edge.
                        half2 m = tex2D(_BlendModulate, i.uv2.zw).rg;
                        t = smoothstep(m.g - m.r, m.g + m.r, t);
                    }
                    albedo = lerp(albedo, second, saturate(t));
                }
                if (_Mode > 0.5 && _Mode < 1.5) clip(albedo.a - _Cutoff);


                float3 n = normalize(i.worldNormal);
                if (_HasBump > 0.5)
                {
                    half3 tn = UnpackNormal(tex2D(_BumpMap, i.uv.xy));
                    tn.xy *= _BumpScale;
                    half3 t = normalize(i.worldTangent.xyz);
                    half3 b = cross(n, t) * (i.worldTangent.w < 0 ? -1 : 1);
                    n = normalize(tn.x * t + tn.y * b + tn.z * n);
                }
                float3 toLight = _WorldSpaceLightPos0.xyz - i.worldPos.xyz;
                float dist = length(toLight);
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos.xyz);
                half3 light = _LightColor0.rgb * atten;
                if (_SfmLightCount > 0.5)
                {
                    // Lights that are not part of a session (the map's own, for characters only) stay off the map.
                    int index = SfmFindLight(_WorldSpaceLightPos0.xyz, normalize(unity_WorldToLight[2].xyz));
                    if (index < 0) return 0;
                    float4 lc = mul(unity_WorldToLight, float4(i.worldPos.xyz, 1));
                    float unityFalloff = tex2D(_LightTextureB0, dot(lc.xyz, lc.xyz).xx).r;
                    light *= SfmFalloff(index, dist) / (max(unityFalloff, 1e-4) * _SfmLightPos[index].w);
                    light *= SFM_GOBO_TINT(index, saturate(lc.xy / lc.w + 0.5), sfm_linear_clamp_sampler);
                }
                half3 color = albedo.rgb * light * saturate(dot(n, toLight / max(dist, 1e-4)));
                color *= 1.0 - saturate(_SelfIllum * albedo.a);
                if (_Mode > 1.5) color *= albedo.a;
                return fixed4(color, 0);
                #endif
            }
            ENDCG
        }
    }
    CustomEditor "MdlUnityImporter.SourceBspShaderGUI"
}
