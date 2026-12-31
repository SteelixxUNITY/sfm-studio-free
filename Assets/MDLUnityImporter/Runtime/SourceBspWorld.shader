// World brushes and displacement terrain of an imported Source BSP map.
// Lighting comes from the map's own baked Source lightmaps (UV2), so the world costs one
// texture lookup per pixel and real-time lights never touch it: they are kept for characters
// and props. Blend materials (WorldVertexTransition) mix two textures by the displacement's
// painted vertex alpha, with the optional $blendmodulatetexture edge.
Shader "Source/BSP World"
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

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Offset [_OffsetFactor], [_OffsetUnits]

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ SHADOWS_SCREEN
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex, _MainTex2, _BlendModulate, _Lightmap, _BumpMap, _EnvMapMask;
            half _RealtimeShadows, _RealtimeShadowStrength;
            half4 _SunLightmapColor, _WorldGradeBaked;
            float4 _MainTex_ST, _MainTex2_ST, _BlendModulate_ST;
            half _BumpScale, _HasBump, _HasEnvMap, _EnvMaskMode, _EnvMapContrast, _EnvMapSaturation, _EnvMapFresnel, _EnvMapLightScale;
            fixed4 _EnvMapTint;
            float4 _MainTexXformS, _MainTexXformT, _MainTex2XformS, _MainTex2XformT, _BlendModulateXformS, _BlendModulateXformT;

            // Our UVs are Source (s, 1 - t): apply the Source matrix in Source space, then flip back.
            float2 SourceTransform(float2 uv, float4 rowS, float4 rowT)
            {
                float2 st = float2(uv.x, 1.0 - uv.y);
                float2 r = float2(dot(rowS.xy, st) + rowS.z, dot(rowT.xy, st) + rowT.z);
                return float2(r.x, 1.0 - r.y);
            }
            fixed4 _Color, _Color2;
            half _HasBlend, _HasModulate, _LightmapScale, _SelfIllum, _Cutoff, _Mode;
            float4 _SourceBspWorldGrade; // global

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;     // xy base, zw blend texture
                float4 uv2 : TEXCOORD1;    // xy lightmap, zw blend modulate
                fixed blend : TEXCOORD2;
                UNITY_FOG_COORDS(3)
                float3 worldPos : TEXCOORD4;
                half3 worldNormal : TEXCOORD5;
                half4 worldTangent : TEXCOORD6;
                SHADOW_COORDS(7)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float2 baseUv = SourceTransform(v.uv, _MainTexXformS, _MainTexXformT);
                float2 blendUv = SourceTransform(v.uv, _MainTex2XformS, _MainTex2XformT);
                float2 modulateUv = SourceTransform(v.uv, _BlendModulateXformS, _BlendModulateXformT);
                o.uv = float4(TRANSFORM_TEX(baseUv, _MainTex), TRANSFORM_TEX(blendUv, _MainTex2));
                o.uv2 = float4(v.uv2, TRANSFORM_TEX(modulateUv, _BlendModulate));
                o.blend = v.color.a;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldTangent = half4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv.xy) * _Color;
                if (_HasBlend > 0.5)
                {
                    fixed4 second = tex2D(_MainTex2, i.uv.zw) * _Color2;
                    half t = i.blend;
                    if (_HasModulate > 0.5)
                    {
                        // Source: smoothstep(g - r, g + r, alpha) gives the painted blend a textured edge.
                        half2 m = tex2D(_BlendModulate, i.uv2.zw).rg;
                        t = smoothstep(m.g - m.r, m.g + m.r, t);
                    }
                    albedo = lerp(albedo, second, saturate(t));
                }
                if (_Mode > 0.5 && _Mode < 1.5) clip(albedo.a - _Cutoff);

                half3 light = tex2D(_Lightmap, i.uv2.xy).rgb * _LightmapScale;
                // Map Lighting (SourceBspLightingController): live lightmap brightness and tint; w = 0 when unused.
                half3 grade = _SourceBspWorldGrade.w > 0.5 ? _SourceBspWorldGrade.rgb : _WorldGradeBaked.w > 0.5 ? _WorldGradeBaked.rgb : half3(1, 1, 1);
                light *= grade;
                #if defined(SHADOWS_SCREEN)
                if (_RealtimeShadows > 0.5 && _SunLightmapColor.a > 0.5)
                {
                    half atten = SHADOW_ATTENUATION(i);
                    half ndl = saturate(dot(normalize(i.worldNormal), _WorldSpaceLightPos0.xyz));
                    half3 direct = _SunLightmapColor.rgb * _LightmapScale * ndl;
                    direct *= grade;
                    const half3 lum = half3(0.2126, 0.7152, 0.0722);
                    half dl = dot(direct, lum);
                    // how much of the sun the bake let through here: 0 in baked shade, 1 in full sun
                    half sunlit = saturate((dot(light, lum) - 0.35 * dl) / max(0.5 * dl, 1e-4));
                    light = max(light - direct * (1 - atten) * sunlit * _RealtimeShadowStrength, light * 0.2);
                }
                #endif
                half3 color = albedo.rgb * light;
                color = lerp(color, albedo.rgb, _SelfIllum * albedo.a);

                if (_HasEnvMap > 0.5)
                {
                    // Source LightmappedGeneric: envmap * tint * mask is added on top of the lit surface.
                    half3 n = normalize(i.worldNormal);
                    half normalAlpha = 1;
                    if (_HasBump > 0.5)
                    {
                        half4 packedN = tex2D(_BumpMap, i.uv.xy);
                        normalAlpha = packedN.a;
                        half3 tn = UnpackNormal(packedN);
                        tn.xy *= _BumpScale;
                        half3 t = normalize(i.worldTangent.xyz);
                        half3 b = cross(n, t) * (i.worldTangent.w < 0 ? -1 : 1);
                        n = normalize(tn.x * t + tn.y * b + tn.z * n);
                    }
                    half3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                    half3 r = reflect(-v, n);
                    half3 env = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, r, 0), unity_SpecCube0_HDR);
                    // smooth hand-over between neighbouring env_cubemap probes
                    if (unity_SpecCube0_BoxMin.w < 0.99999)
                    {
                        half3 env1 = DecodeHDR(UNITY_SAMPLE_TEXCUBE_SAMPLER_LOD(unity_SpecCube1, unity_SpecCube0, r, 0), unity_SpecCube1_HDR);
                        env = lerp(env1, env, unity_SpecCube0_BoxMin.w);
                    }
                    half3 sq = env * env;
                    env = lerp(env, sq, _EnvMapContrast);
                    env = lerp(dot(env, half3(0.299, 0.587, 0.114)).xxx, env, _EnvMapSaturation);
                    half mask = _EnvMaskMode < 0.5 ? 1 : _EnvMaskMode < 1.5 ? tex2D(_EnvMapMask, i.uv.xy).r : _EnvMaskMode < 2.5 ? 1 - albedo.a : normalAlpha;
                    half fresnel = lerp(1, pow(1 - saturate(dot(n, v)), 5), _EnvMapFresnel);
                    half shade = lerp(1, saturate(dot(light, half3(0.333, 0.333, 0.333))), _EnvMapLightScale);
                    color += env * _EnvMapTint.rgb * mask * fresnel * shade;
                }
                fixed4 result = fixed4(color, _Mode > 1.5 ? albedo.a : 1);
                if (_Mode > 2.5) result.rgb *= albedo.a;
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }

        Pass
        {
            Name "SHADOWCASTER"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            ZWrite On

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST, _MainTexXformS, _MainTexXformT;
            fixed4 _Color;
            half _Cutoff, _Mode;

            struct v2f
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                float2 st = float2(v.texcoord.x, 1.0 - v.texcoord.y);
                float2 r = float2(dot(_MainTexXformS.xy, st) + _MainTexXformS.z, dot(_MainTexXformT.xy, st) + _MainTexXformT.z);
                o.uv = TRANSFORM_TEX(float2(r.x, 1.0 - r.y), _MainTex);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Mode > 0.5) clip(tex2D(_MainTex, i.uv).a * _Color.a - (_Mode < 1.5 ? _Cutoff : 0.5));
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceBspShaderGUI"
}
