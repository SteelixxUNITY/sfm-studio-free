// SFM / Source "EyeRefract" for Unity 2022 Built-in RP.
//
// Works the way Source Filmmaker draws eyes: the eyeball is a sphere in world space and the iris is
// PROJECTED onto it from the direction the eye is looking. The SfmEyeRig component sends the eye
// origin and the two iris projection vectors every frame, so moving the rig's "SFM Eye Target"
// GameObject makes the eyes look at it. No bones, blend shapes or UV tricks are involved.
//
// VMT parameters covered: $iris $corneatexture $corneabumpstrength $parallaxstrength $dilation
// $ambientoccltexture $ambientocclcolor $lightwarptexture $envmap $glossiness $halflambert
// $raytracesphere $spheretexkillcombo, plus the old "Eyes" shader ($basetexture sclera + $iris).
//
// Solid, so it writes depth: SFM Fog and SFM AO treat it like any other opaque Source material.
Shader "SFM/Eye Refract"
{
    Properties
    {
        _IrisTex ("Iris ($iris)", 2D) = "white" {}
        _CorneaTex ("Cornea ($corneatexture) - sRGB off", 2D) = "black" {}
        _OcclusionTex ("Ambient Occlusion ($ambientoccltexture)", 2D) = "white" {}
        _LightwarpTex ("Light Warp ($lightwarptexture)", 2D) = "white" {}
        _ScleraTex ("Sclera ($basetexture, old Eyes shader)", 2D) = "white" {}
        [NoScaleOffset] _EnvCube ("Eye Reflection Cubemap ($envmap)", Cube) = "black" {}

        _BaseColor ("Eye Tint", Color) = (1,1,1,1)
        _IrisSize ("Iris Size", Range(0.25, 4)) = 1
        _Dilation ("Pupil Dilation ($dilation)", Range(0, 1)) = 0.5
        _IrisRadiusUV ("Iris Radius In Texture", Range(0.05, 0.5)) = 0.2
        _ParallaxStrength ("Parallax Strength ($parallaxstrength)", Range(0, 1)) = 0.25
        _CorneaBumpStrength ("Cornea Bump ($corneabumpstrength)", Range(0, 4)) = 1

        _AmbientOcclColor ("AO Color ($ambientocclcolor)", Color) = (0.33, 0.33, 0.33, 1)
        _OcclusionGamma ("AO Gamma", Range(0.5, 3)) = 2.2

        _Glossiness ("Glossiness ($glossiness)", Range(0, 1)) = 0.5
        _GlintExponent ("Glint Tightness", Range(8, 400)) = 150
        _GlintStrength ("Glint Strength", Range(0, 12)) = 4
        _ScleraGloss ("Sclera Wetness", Range(0, 1)) = 0.35
        _EnvStrength ("Reflection Strength", Range(0, 2)) = 0.5
        _EnvBlur ("Reflection Blur", Range(0, 6)) = 0

        [Enum(EyeRefract,0,Legacy Eyes,1)] _EyeMode ("Eye Shader", Float) = 0
        [ToggleUI] _HalfLambert ("Half Lambert", Float) = 1
        [ToggleUI] _RaytraceSphere ("Raytrace Sphere ($raytracesphere)", Float) = 1
        [ToggleUI] _SphereTexKillCombo ("Clip Outside Sphere ($spheretexkillcombo)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [HideInInspector] _IrisTexturePresent ("Has Iris", Float) = 1
        [HideInInspector] _CorneaTexturePresent ("Has Cornea", Float) = 0
        [HideInInspector] _OcclusionTexturePresent ("Has AO", Float) = 0
        [HideInInspector] _LightwarpTexturePresent ("Has Lightwarp", Float) = 0
        [HideInInspector] _HasEnvCube ("Has Env Cube", Float) = 0

        // Written per renderer by SfmEyeRig (MaterialPropertyBlock). World space.
        [HideInInspector] _EyeRigged ("Rigged Eye Count", Float) = 0
        [HideInInspector] _EyeOrigin ("Eye Origin / Radius", Vector) = (0,0,0,0.0125)
        [HideInInspector] _IrisU ("Iris Projection U", Vector) = (1,0,0,0.5)
        [HideInInspector] _IrisV ("Iris Projection V", Vector) = (0,1,0,0.5)
        [HideInInspector] _EyeOrigin2 ("Eye Origin / Radius 2", Vector) = (0,0,0,0.0125)
        [HideInInspector] _IrisU2 ("Iris Projection U 2", Vector) = (1,0,0,0.5)
        [HideInInspector] _IrisV2 ("Iris Projection V 2", Vector) = (0,1,0,0.5)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]

        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "AutoLight.cginc"

        sampler2D _IrisTex;
        sampler2D _CorneaTex;
        sampler2D _OcclusionTex;
        sampler2D _LightwarpTex;
        sampler2D _ScleraTex;
        samplerCUBE _EnvCube;

        fixed4 _BaseColor;
        fixed4 _AmbientOcclColor;
        float _IrisSize;
        float _Dilation;
        float _IrisRadiusUV;
        float _ParallaxStrength;
        float _CorneaBumpStrength;
        float _OcclusionGamma;
        float _Glossiness;
        float _GlintExponent;
        float _GlintStrength;
        float _ScleraGloss;
        float _EnvStrength;
        float _EnvBlur;
        float _EyeMode;
        float _HalfLambert;
        float _RaytraceSphere;
        float _SphereTexKillCombo;
        float _IrisTexturePresent;
        float _CorneaTexturePresent;
        float _OcclusionTexturePresent;
        float _LightwarpTexturePresent;
        float _HasEnvCube;

        float _EyeRigged;
        float4 _EyeOrigin;
        float4 _IrisU;
        float4 _IrisV;
        float4 _EyeOrigin2;
        float4 _IrisU2;
        float4 _IrisV2;

        struct EyeAppdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // everything below is for the lit passes; the shadow caster pass has its own small program
        #if !defined(UNITY_PASS_SHADOWCASTER)
        struct EyeV2F
        {
            float4 pos : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 worldPos : TEXCOORD1;
            float3 worldNormal : TEXCOORD2;
            LIGHTING_COORDS(3, 4)
            UNITY_VERTEX_OUTPUT_STEREO
        };

        struct EyeSurface
        {
            float3 albedo;
            float3 ao;
            float3 sphereNormal;
            float3 irisNormal;
            float3 corneaNormal;
            float3 viewDir;
            float corneaMask;
        };

        EyeV2F EyeVert(EyeAppdata v)
        {
            EyeV2F o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_OUTPUT(EyeV2F, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.uv;
            o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.worldNormal = UnityObjectToWorldNormal(v.normal);
            TRANSFER_VERTEX_TO_FRAGMENT(o);
            return o;
        }

        EyeSurface EvaluateEye(EyeV2F i)
        {
            EyeSurface s;
            float3 worldPos = i.worldPos;

            // direction from the camera into the scene (works for orthographic cameras too)
            float3 rayDir = unity_OrthoParams.w > 0.5
                ? normalize(-UNITY_MATRIX_V[2].xyz)
                : normalize(worldPos - _WorldSpaceCameraPos);
            float3 viewDir = -rayDir;

            // one material can cover both eyes: use whichever eyeball this pixel is closer to
            float4 origin = _EyeOrigin;
            float4 projU = _IrisU;
            float4 projV = _IrisV;
            if (_EyeRigged > 1.5)
            {
                float3 toFirst = worldPos - _EyeOrigin.xyz;
                float3 toSecond = worldPos - _EyeOrigin2.xyz;
                if (dot(toSecond, toSecond) < dot(toFirst, toFirst))
                {
                    origin = _EyeOrigin2;
                    projU = _IrisU2;
                    projV = _IrisV2;
                }
            }

            float3 normal = normalize(i.worldNormal);
            float3 tangent;
            float3 bitangent;
            float2 corneaUv;
            float killed = 0.0;

            if (_EyeRigged > 0.5)
            {
                if (_RaytraceSphere > 0.5)
                {
                    // $raytracesphere: slide the pixel onto a mathematically perfect eyeball
                    float3 toCenter = worldPos - origin.xyz;
                    float b = dot(toCenter, rayDir);
                    float c = dot(toCenter, toCenter) - origin.w * origin.w;
                    float h = b * b - c;
                    if (h > 0.0)
                        worldPos += rayDir * (-b - sqrt(h));
                    else
                        killed = 1.0;
                }

                normal = normalize(worldPos - origin.xyz);
                corneaUv = float2(dot(projU.xyz, worldPos) + projU.w, dot(projV.xyz, worldPos) + projV.w);

                float3 uDir = normalize(projU.xyz + float3(1e-6, 0.0, 0.0));
                tangent = normalize(uDir - normal * dot(normal, uDir) + float3(0.0, 1e-6, 0.0));
                bitangent = cross(normal, tangent);
                if (dot(bitangent, projV.xyz) < 0.0)
                    bitangent = -bitangent;
            }
            else
            {
                // no rig yet: fall back to the mesh UVs so the eye is still readable
                corneaUv = i.uv * 2.0 - 0.5;
                tangent = normalize(cross(float3(0.0, 1.0, 0.0), normal) + float3(1e-6, 0.0, 0.0));
                bitangent = cross(normal, tangent);
            }

            if (killed > 0.5 && _SphereTexKillCombo > 0.5)
                discard;

            corneaUv = (corneaUv - 0.5) / max(_IrisSize, 0.01) + 0.5;
            float inside = step(0.0, corneaUv.x) * step(corneaUv.x, 1.0) * step(0.0, corneaUv.y) * step(corneaUv.y, 1.0);

            // cornea texture: RG = normal, B = iris depth (parallax), A = cornea mask
            float4 cornea = tex2Dlod(_CorneaTex, float4(saturate(corneaUv), 0.0, 0.0));
            float corneaRadius = length(corneaUv - 0.5) * 2.0;
            float bulge = saturate(1.0 - corneaRadius);
            float4 proceduralCornea = float4(0.5, 0.5, bulge, smoothstep(1.0, 0.85, corneaRadius));
            cornea = lerp(proceduralCornea, cornea, step(0.5, _CorneaTexturePresent));
            cornea = lerp(float4(0.5, 0.5, 0.0, 0.0), cornea, inside);

            float2 corneaTilt = (cornea.rg * 2.0 - 1.0) * _CorneaBumpStrength;

            // the iris texture covers twice the area of the cornea texture (it includes the sclera)
            float3 tangentView = float3(dot(viewDir, tangent), dot(viewDir, bitangent), dot(viewDir, normal));
            float2 sphereUv = corneaUv * 0.5 + 0.25;
            float2 parallax = tangentView.xy / (1.0 + max(tangentView.z, 0.0)) * cornea.b * _ParallaxStrength;
            float2 irisUv = sphereUv - parallax;

            // $dilation: 0.5 leaves the texture alone, 1 opens the pupil, 0 closes it
            float2 fromCenter = irisUv - 0.5;
            float pupilWeight = saturate(1.0 - length(fromCenter) / max(_IrisRadiusUV, 0.01));
            float dilate = (_Dilation - 0.5) * 1.6;
            irisUv = 0.5 + fromCenter * (1.0 - dilate * pupilWeight);

            float4 iris = tex2D(_IrisTex, saturate(irisUv));

            // fallback when the VMT's $iris texture could not be found
            float irisRadius = length(irisUv - 0.5);
            float3 procedural = lerp(float3(0.93, 0.93, 0.95), float3(0.16, 0.30, 0.42), smoothstep(_IrisRadiusUV, _IrisRadiusUV * 0.9, irisRadius));
            procedural = lerp(procedural, float3(0.01, 0.01, 0.01), smoothstep(_IrisRadiusUV * 0.45, _IrisRadiusUV * 0.38, irisRadius));
            float3 albedo = lerp(procedural, iris.rgb, step(0.5, _IrisTexturePresent));

            // old "Eyes" shader: sclera from the mesh UVs, iris texture blended over it by alpha
            float4 legacyIris = tex2D(_IrisTex, saturate(corneaUv));
            float3 sclera = tex2D(_ScleraTex, i.uv).rgb;
            float3 legacyAlbedo = lerp(sclera, legacyIris.rgb, legacyIris.a * inside * step(0.5, _IrisTexturePresent));
            albedo = lerp(albedo, legacyAlbedo, step(0.5, _EyeMode));

            float3 occlusionSample = pow(max(tex2D(_OcclusionTex, i.uv).rgb, 1e-4), _OcclusionGamma);
            float3 occlusion = lerp(_AmbientOcclColor.rgb, float3(1.0, 1.0, 1.0), occlusionSample);

            s.albedo = albedo * _BaseColor.rgb;
            s.ao = lerp(float3(1.0, 1.0, 1.0), occlusion, step(0.5, _OcclusionTexturePresent));
            s.sphereNormal = normal;
            s.corneaNormal = normalize(tangent * corneaTilt.x + bitangent * corneaTilt.y + normal);
            // the iris is a bowl behind the cornea, so its shading normal tilts the opposite way
            s.irisNormal = normalize(tangent * (-corneaTilt.x * 2.5) + bitangent * (-corneaTilt.y * 2.5) + normal);
            s.viewDir = viewDir;
            s.corneaMask = cornea.a;
            return s;
        }

        float3 EyeDirectLight(EyeSurface s, float3 lightDir, float3 lightColor)
        {
            float nDotL = dot(s.irisNormal, lightDir);
            float wrapped = saturate(nDotL * 0.5 + 0.5);
            float diffuse = lerp(saturate(nDotL), wrapped * wrapped, step(0.5, _HalfLambert));
            float3 warp = 2.0 * tex2Dlod(_LightwarpTex, float4(clamp(diffuse, 0.02, 0.98), 0.5, 0.0, 0.0)).rgb;
            float3 diffuseColor = lerp(diffuse.xxx, warp, step(0.5, _LightwarpTexturePresent));

            // the bright "glint" that makes Source eyes look wet
            float3 reflected = reflect(-s.viewDir, s.corneaNormal);
            float glint = pow(saturate(dot(reflected, lightDir)), max(_GlintExponent, 1.0));
            glint *= _Glossiness * _GlintStrength * lerp(_ScleraGloss, 1.0, s.corneaMask);
            glint *= saturate(dot(s.sphereNormal, lightDir) * 4.0 + 0.5);

            return (s.albedo * diffuseColor + glint) * lightColor * s.ao;
        }
        #endif
        ENDCG

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex EyeVert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma skip_variants LIGHTMAP_ON DYNAMICLIGHTMAP_ON DIRLIGHTMAP_COMBINED SHADOWS_SHADOWMASK LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile_instancing

            fixed4 frag(EyeV2F i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                EyeSurface s = EvaluateEye(i);
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);

                float3 lightDir = normalize(_WorldSpaceLightPos0.xyz + float3(0.0, 1e-6, 0.0));
                float3 color = EyeDirectLight(s, lightDir, _LightColor0.rgb * atten);

                float3 ambient = max(ShadeSH9(float4(s.irisNormal, 1.0)), 0.0);
                #if defined(VERTEXLIGHT_ON)
                ambient += Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
                    unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb, unity_LightColor[3].rgb,
                    unity_4LightAtten0, i.worldPos, s.irisNormal);
                #endif
                color += s.albedo * ambient * s.ao;

                // $envmap: a soft reflection of the surroundings on the cornea
                float3 reflected = reflect(-s.viewDir, s.corneaNormal);
                float3 customEnv = texCUBElod(_EnvCube, float4(reflected, _EnvBlur)).rgb;
                float4 probeSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflected, _EnvBlur);
                float3 probeEnv = DecodeHDR(probeSample, unity_SpecCube0_HDR);
                float3 environment = lerp(probeEnv, customEnv, step(0.5, _HasEnvCube));
                float facing = saturate(dot(s.sphereNormal, s.viewDir));
                float fresnel = 0.2 + 0.8 * pow(1.0 - facing, 4.0);
                color += environment * _EnvStrength * _Glossiness * fresnel * lerp(_ScleraGloss, 1.0, s.corneaMask) * s.ao;

                return fixed4(color, 1.0);
            }
            ENDCG
        }

        Pass
        {
            Name "FORWARD_ADD"
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex EyeVert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_instancing

            fixed4 frag(EyeV2F i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                EyeSurface s = EvaluateEye(i);
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                float3 lightDir = normalize(UnityWorldSpaceLightDir(i.worldPos) + float3(0.0, 1e-6, 0.0));
                float3 color = EyeDirectLight(s, lightDir, _LightColor0.rgb * atten);
                return fixed4(color, 1.0);
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing

            struct ShadowAppdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowV2F
            {
                V2F_SHADOW_CASTER;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ShadowV2F vertShadow(ShadowAppdata v)
            {
                ShadowV2F o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(ShadowV2F, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            fixed4 fragShadow(ShadowV2F i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }

    Fallback Off
    CustomEditor "SfmStudio.SfmEyeShaderGUI"
}
