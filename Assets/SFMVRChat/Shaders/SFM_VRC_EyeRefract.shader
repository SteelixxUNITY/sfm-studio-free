// SFM / Source "EyeRefract" for VRChat avatars (PC).
//
// Same look as "SFM/Eye Refract", but it needs NO script. The SFM -> VRChat converter bakes the
// iris projection into the mesh (UV1 = cornea UV, TANGENT = iris U axis) and skins every eyeball
// to its own LeftEye / RightEye bone. VRChat's eye-look system rotates those bones, so the iris
// follows wherever VRChat makes the avatar look (other players, mirrors, eye tracking).
//
// Quest cannot use custom shaders: the converter uses VRChat/Mobile/Toon Lit there instead.
Shader "SFM/VRChat/Eye Refract (Baked)"
{
    Properties
    {
        _IrisTex ("Iris ($iris)", 2D) = "white" {}
        _CorneaTex ("Cornea ($corneatexture) - sRGB off", 2D) = "black" {}
        _OcclusionTex ("Ambient Occlusion ($ambientoccltexture)", 2D) = "white" {}
        _LightwarpTex ("Light Warp ($lightwarptexture)", 2D) = "white" {}
        _ScleraTex ("Sclera ($basetexture, old Eyes shader)", 2D) = "white" {}
        [NoScaleOffset] _EnvTex ("Eye Reflection Texture (flat, like SFM)", 2D) = "black" {}
        [Enum(Sphere,0,Panorama,1,Screen,2)] _EnvTexMode ("Reflection Texture Mapping", Float) = 0
        [HideInInspector] _HasEnvTex ("Has Env Tex", Float) = 0
        [NoScaleOffset] _EnvCube ("Eye Reflection Cubemap ($envmap)", Cube) = "black" {}

        _BaseColor ("Eye Tint", Color) = (1,1,1,1)
        _IrisSize ("Iris Size", Range(0.25, 4)) = 1
        _EyeLookX ("Look X (- left / + right)", Range(-1, 1)) = 0
        _EyeLookY ("Look Y (- down / + up)", Range(-1, 1)) = 0
        _EyeLookRange ("Look Range", Range(0, 0.6)) = 0.28
        _Dilation ("Pupil Dilation ($dilation)", Range(0, 1)) = 0.5
        _IrisRadiusUV ("Iris Radius In Texture", Range(0.05, 0.5)) = 0.2
        _ParallaxStrength ("Parallax Strength ($parallaxstrength)", Range(0, 1)) = 0.25
        _CorneaBumpStrength ("Cornea Bump ($corneabumpstrength)", Range(0, 4)) = 1

        // ---- iris detail (make a small SFM iris read clearly up close and from far away)
        _IrisSharpness ("Iris Sharpness (mip bias)", Range(0, 1)) = 0.5
        [ToggleUI] _IrisSmooth ("Smooth Upscale (bicubic)", Float) = 1
        _IrisDetail ("Iris Detail (sharpen)", Range(0, 3)) = 0.6
        _IrisBrightness ("Iris Brightness", Range(0, 4)) = 1
        _IrisContrast ("Iris Contrast", Range(0, 3)) = 1
        _IrisSaturation ("Iris Color Strength", Range(0, 3)) = 1
        [HDR] _IrisTint ("Iris Tint", Color) = (1,1,1,1)
        _LimbalRing ("Dark Ring Around Iris", Range(0, 1)) = 0

        _AmbientOcclColor ("AO Color ($ambientocclcolor)", Color) = (0.33, 0.33, 0.33, 1)
        _OcclusionGamma ("AO Gamma", Range(0.5, 3)) = 2.2

        _Glossiness ("Glossiness ($glossiness)", Range(0, 1)) = 0.5
        _GlintExponent ("Glint Tightness", Range(8, 400)) = 150
        _GlintStrength ("Glint Strength", Range(0, 50)) = 4
        _ScleraGloss ("Sclera Wetness", Range(0, 1)) = 0.35
        _EnvStrength ("Reflection Strength", Range(0, 20)) = 0.5
        [HDR] _EnvTint ("Reflection Tint", Color) = (1,1,1,1)
        _EnvContrast ("Reflection Contrast", Range(0.25, 6)) = 1
        _EnvFresnel ("Reflection Edge Only", Range(0, 1)) = 1
        _EnvMinBrightness ("Reflection Fill (dark worlds)", Range(0, 2)) = 0
        _EnvOnSclera ("Reflection On Eye White", Range(0, 1)) = 1
        [ToggleUI] _EnvIgnoreGloss ("Reflection Ignores Glossiness", Float) = 0
        _EnvBlur ("Reflection Blur", Range(0, 6)) = 0

        // ---- glow (emission). Animatable in VRChat clips.
        [ToggleUI] _IrisGlow ("Iris Glow", Float) = 0
        [HDR] _IrisGlowColor ("Iris Glow Color", Color) = (0.3, 0.8, 1, 1)
        _IrisGlowStrength ("Iris Glow Brightness", Range(0, 30)) = 3
        [ToggleUI] _IrisGlowUseIrisColor ("Iris Glow Uses Iris Colors", Float) = 1
        _IrisGlowTex ("Iris Glow Mask (optional)", 2D) = "white" {}
        _IrisGlowPupil ("Pupil Stays Dark", Range(0, 1)) = 0.8
        [ToggleUI] _EyeGlow ("Full Eye Glow", Float) = 0
        [HDR] _EyeGlowColor ("Full Eye Glow Color", Color) = (1, 0.15, 0.1, 1)
        _EyeGlowStrength ("Full Eye Glow Brightness", Range(0, 30)) = 2
        [ToggleUI] _EyeGlowUseEyeColor ("Full Eye Glow Uses Eye Colors", Float) = 0
        _EyeGlowTex ("Full Eye Glow Mask (optional)", 2D) = "white" {}
        _GlowPulseSpeed ("Glow Pulse Speed", Range(0, 20)) = 0
        _GlowPulseAmount ("Glow Pulse Amount", Range(0, 1)) = 0.5

        [ToggleUI] _RaytraceSphere ("Raytrace Sphere ($raytracesphere)", Float) = 1
        [ToggleUI] _SphereTexKillCombo ("Clip Outside Sphere ($spheretexkillcombo)", Float) = 0
        _OriginalShading ("Show Original Eye Behind", Range(0, 1)) = 1
        _OriginalEyeTex ("Original Eye Texture (optional, mesh UVs)", 2D) = "white" {}
        [HideInInspector] _OriginalEyeTexPresent ("Has Original Eye Tex", Float) = 0
        [Enum(EyeRefract,0,Legacy Eyes,1)] _EyeMode ("Eye Shader", Float) = 0
        [ToggleUI] _HalfLambert ("Half Lambert", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [HideInInspector] _IrisTexturePresent ("Has Iris", Float) = 1
        [HideInInspector] _CorneaTexturePresent ("Has Cornea", Float) = 0
        [HideInInspector] _OcclusionTexturePresent ("Has AO", Float) = 0
        [HideInInspector] _LightwarpTexturePresent ("Has Lightwarp", Float) = 0
        [HideInInspector] _HasEnvCube ("Has Env Cube", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="Toon" }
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
        sampler2D _EnvTex;
        float _EnvTexMode;
        float _HasEnvTex;

        fixed4 _BaseColor;
        fixed4 _AmbientOcclColor;
        float _IrisSize;
        float _EyeLookX;
        float _EyeLookY;
        float _EyeLookRange;
        float _Dilation;
        float _IrisRadiusUV;
        float _ParallaxStrength;
        float _CorneaBumpStrength;
        float4 _IrisTex_TexelSize;
        float _IrisSharpness;
        float _IrisSmooth;
        float _IrisDetail;
        float _IrisBrightness;
        float _IrisContrast;
        float _IrisSaturation;
        float4 _IrisTint;
        float _LimbalRing;
        float _OcclusionGamma;
        float _Glossiness;
        float _GlintExponent;
        float _GlintStrength;
        float _ScleraGloss;
        float _EnvStrength;
        float _EnvBlur;
        float4 _EnvTint;
        float _EnvContrast;
        float _EnvFresnel;
        float _EnvMinBrightness;
        float _EnvOnSclera;
        float _EnvIgnoreGloss;
        float _EyeMode;
        float _HalfLambert;
        float _RaytraceSphere;
        float _SphereTexKillCombo;
        float _OriginalShading;
        sampler2D _OriginalEyeTex;
        float _OriginalEyeTexPresent;
        float _IrisTexturePresent;
        float _CorneaTexturePresent;
        float _OcclusionTexturePresent;
        float _LightwarpTexturePresent;
        float _HasEnvCube;

        float _IrisGlow;
        float4 _IrisGlowColor;
        float _IrisGlowStrength;
        float _IrisGlowUseIrisColor;
        sampler2D _IrisGlowTex;
        float _IrisGlowPupil;
        float _EyeGlow;
        float4 _EyeGlowColor;
        float _EyeGlowStrength;
        float _EyeGlowUseEyeColor;
        sampler2D _EyeGlowTex;
        float _GlowPulseSpeed;
        float _GlowPulseAmount;

        struct EyeAppdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;   // baked iris U axis (w = bitangent sign)
            float2 uv : TEXCOORD0;      // original mesh UV (sclera / AO)
            float2 uv1 : TEXCOORD1;     // baked cornea UV (0.5,0.5 = pupil), older conversions
            float2 uv2 : TEXCOORD2;     // x = cornea units per object unit, y = eyeball radius (object units)
            float3 uv3 : TEXCOORD3;     // x = rest distance from this vertex to the eyeball centre, in cornea units
            float3 uv4 : TEXCOORD4;     // the eye mesh's original normal, in the eye frame (U, V, look)
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        #if !defined(UNITY_PASS_SHADOWCASTER)
        struct EyeV2F
        {
            float4 pos : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 worldPos : TEXCOORD1;
            float3 worldNormal : TEXCOORD2;
            LIGHTING_COORDS(3, 4)
            float4 corneaUv : TEXCOORD5;   // xy = baked cornea UV, zw = eye params (uv2)
            float4 worldTangent : TEXCOORD6;
            float3 eyePos : TEXCOORD7;     // world-oriented offset from the eyeball centre, in cornea units (1 = iris width)
            float3 meshNormal : TEXCOORD8; // original eye-mesh normal, eye frame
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
            float3 emission;
        };

        EyeV2F EyeVert(EyeAppdata v)
        {
            EyeV2F o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_OUTPUT(EyeV2F, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.uv;
            o.corneaUv = float4(v.uv1, 0.0, 0.0);
            // TANGENT points from this vertex to the eyeball centre. Shape keys bend it along with the vertex (the
            // converter writes matching tangent deltas) and its length grows/shrinks with the distance, so the centre
            // found here is the real one even while a shape key moves the eyeball. NORMAL = look direction.
            o.corneaUv.w = v.uv2.y;
            float tLen = length(v.tangent.xyz);
            float nLen = max(length(v.normal), 1e-6);
            float3 toCenter = normalize(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz) + float3(0.0, 0.0, 1e-7));
            o.eyePos = -toCenter * v.uv3.x * (tLen / nLen);
            o.meshNormal = v.uv4;
            o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.worldNormal = UnityObjectToWorldNormal(v.normal);
            o.worldTangent = float4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w < 0.0 ? -1.0 : 1.0);
            TRANSFER_VERTEX_TO_FRAGMENT(o);
            return o;
        }

        // ---- high quality iris sampling: SFM irises are small (128-512 px), so up close plain bilinear looks
        // blocky / soft. Bicubic hides the texel grid, a negative mip bias keeps it crisp from far, and an unsharp
        // mask brings the fibre detail back.
        float4 IrisTap(float2 uv)
        {
            return tex2Dbias(_IrisTex, float4(uv, 0.0, -_IrisSharpness * 1.5));
        }

        float4 CubicWeights(float v)
        {
            float4 n = float4(1.0, 2.0, 3.0, 4.0) - v;
            float4 s = n * n * n;
            float x = s.x;
            float y = s.y - 4.0 * s.x;
            float z = s.z - 4.0 * s.y + 6.0 * s.x;
            float w = 6.0 - x - y - z;
            return float4(x, y, z, w) * (1.0 / 6.0);
        }

        float4 IrisBicubic(float2 uv)
        {
            float2 size = _IrisTex_TexelSize.zw;
            float2 st = uv * size - 0.5;
            float2 iuv = floor(st);
            float2 fuv = st - iuv;
            float4 xc = CubicWeights(fuv.x);
            float4 yc = CubicWeights(fuv.y);
            float4 c = iuv.xxyy + float2(-0.5, 1.5).xyxy;
            float4 sum = float4(xc.xz + xc.yw, yc.xz + yc.yw);
            float4 off = (c + float4(xc.yw, yc.yw) / sum) * _IrisTex_TexelSize.xxyy;
            float4 s0 = IrisTap(off.xz);
            float4 s1 = IrisTap(off.yz);
            float4 s2 = IrisTap(off.xw);
            float4 s3 = IrisTap(off.yw);
            float sx = sum.x / (sum.x + sum.y);
            float sy = sum.z / (sum.z + sum.w);
            return lerp(lerp(s3, s2, sx), lerp(s1, s0, sx), sy);
        }

        float4 SampleIrisHQ(float2 uv)
        {
            float4 c = _IrisSmooth > 0.5 ? IrisBicubic(uv) : IrisTap(uv);
            if (_IrisDetail > 0.001)
            {
                float2 t = _IrisTex_TexelSize.xy;
                float4 blur = (IrisTap(uv + float2(t.x, 0.0)) + IrisTap(uv - float2(t.x, 0.0)) +
                               IrisTap(uv + float2(0.0, t.y)) + IrisTap(uv - float2(0.0, t.y))) * 0.25;
                c.rgb = max(c.rgb + (c.rgb - blur.rgb) * _IrisDetail, 0.0);
            }
            return c;
        }

        float3 GradeIris(float3 c)
        {
            float luma = dot(c, float3(0.2126, 0.7152, 0.0722));
            c = lerp(luma.xxx, c, _IrisSaturation);
            c = (c - 0.5) * _IrisContrast + 0.5;
            return max(c, 0.0) * _IrisBrightness * _IrisTint.rgb;
        }

        EyeSurface EvaluateEye(EyeV2F i)
        {
            EyeSurface s;
            float3 worldPos = i.worldPos;
            float3 rayDir = unity_OrthoParams.w > 0.5
                ? normalize(-UNITY_MATRIX_V[2].xyz)
                : normalize(worldPos - _WorldSpaceCameraPos);
            float3 viewDir = -rayDir;

            float3 normal = normalize(i.worldNormal);
            float3 tangent;
            float3 bitangent;
            float2 baseUv;
            float behind = 0.0;   // 1 = this pixel shows the original eye (the mesh poked out past the raytraced eyeball)

            if (i.corneaUv.w > 0.0)
            {
                // Same as SFM: a perfect eyeball sphere, iris projected per pixel from the eye's look frame.
                // The mesh, its UVs and its blend shapes can't stretch it.
                float radius = i.corneaUv.w;
                float3 F = normalize(i.worldNormal);
                // iris "sideways" axis: level with the world (the iris is round, so its roll doesn't show)
                float3 U = cross(F, float3(0.0, 1.0, 0.0));
                U = dot(U, U) > 1e-4 ? normalize(U) : float3(1.0, 0.0, 0.0);
                float3 V = cross(U, F);
                float3 p = float3(dot(i.eyePos, U), dot(i.eyePos, V), dot(i.eyePos, F));
                float3 ray = float3(dot(rayDir, U), dot(rayDir, V), dot(rayDir, F));
                float b = dot(p, ray);
                float h = b * b - (dot(p, p) - radius * radius);
                float onSphere = 1.0;
                if (h > 0.0)
                {
                    if (_RaytraceSphere > 0.5) p += ray * (-b - sqrt(h));
                }
                else if (_SphereTexKillCombo > 0.5)
                {
                    discard;
                }
                else
                {
                    onSphere = 0.0;
                }
                normal = normalize(U * p.x + V * p.y + F * (p.z + 1e-6));
                // outside the eyeball (the mesh pokes out, e.g. a shape key opens the eye wide): light it with the
                // eye mesh's own normal, the way SFM shows the original eye there, instead of a normal facing away
                float3 mn = i.meshNormal;
                if (dot(mn, mn) > 1e-6)
                {
                    float3 meshN = normalize(U * mn.x + V * mn.y + F * mn.z);
                    normal = normalize(lerp(normal, meshN, (1.0 - onSphere) * _OriginalShading));
                }
                // The original eye sits behind the raytraced one: where the ray misses the eyeball (a shape key pulled
                // the eye mesh down / out), draw the eye the normal way, from the mesh's own UVs, like before converting.
                behind = (1.0 - onSphere) * step(0.5, _OriginalShading);
                baseUv = lerp(p.xy + 0.5, i.uv * 2.0 - 0.5, behind);
                tangent = normalize(U - normal * dot(normal, U) + float3(0.0, 1e-6, 0.0));
                bitangent = cross(normal, tangent);
                if (dot(bitangent, V) < 0.0) bitangent = -bitangent;
            }
            else
            {
                // eyes converted by an older version: projection baked per vertex
                float3 uDir = i.worldTangent.xyz + float3(1e-6, 0.0, 0.0);
                tangent = normalize(uDir - normal * dot(normal, uDir) + float3(0.0, 1e-6, 0.0));
                bitangent = cross(normal, tangent) * i.worldTangent.w;
                baseUv = i.corneaUv.xy;
            }

            // Material-driven look: slides the iris over the eyeball. Clamped to a circle so it can never leave
            // the eye, and it stacks with VRChat's bone eye look. Animate _EyeLookX/_EyeLookY in any clip.
            float2 look = float2(_EyeLookX, _EyeLookY);
            look *= min(1.0, 1.0 / max(length(look), 1e-4));
            float2 corneaUv = (baseUv - look * _EyeLookRange - 0.5) / max(_IrisSize, 0.01) + 0.5;
            float inside = step(0.0, corneaUv.x) * step(corneaUv.x, 1.0) * step(0.0, corneaUv.y) * step(corneaUv.y, 1.0);

            float4 cornea = tex2Dlod(_CorneaTex, float4(saturate(corneaUv), 0.0, 0.0));
            float corneaRadius = length(corneaUv - 0.5) * 2.0;
            float bulge = saturate(1.0 - corneaRadius);
            float4 proceduralCornea = float4(0.5, 0.5, bulge, smoothstep(1.0, 0.85, corneaRadius));
            cornea = lerp(proceduralCornea, cornea, step(0.5, _CorneaTexturePresent));
            cornea = lerp(float4(0.5, 0.5, 0.0, 0.0), cornea, inside);

            float2 corneaTilt = (cornea.rg * 2.0 - 1.0) * _CorneaBumpStrength;

            float3 tangentView = float3(dot(viewDir, tangent), dot(viewDir, bitangent), dot(viewDir, normal));
            float2 sphereUv = corneaUv * 0.5 + 0.25;
            float2 parallax = tangentView.xy / (1.0 + max(tangentView.z, 0.0)) * cornea.b * _ParallaxStrength;
            float2 irisUv = sphereUv - parallax;

            float2 fromCenter = irisUv - 0.5;
            float pupilWeight = saturate(1.0 - length(fromCenter) / max(_IrisRadiusUV, 0.01));
            float dilate = (_Dilation - 0.5) * 1.6;
            irisUv = 0.5 + fromCenter * (1.0 - dilate * pupilWeight);

            float4 iris = SampleIrisHQ(saturate(irisUv));
            iris.rgb = GradeIris(iris.rgb);
            float irisRadius = length(irisUv - 0.5);
            // optional dark limbal ring around the iris edge (makes the iris pop from a distance)
            iris.rgb *= 1.0 - _LimbalRing * smoothstep(_IrisRadiusUV * 0.75, _IrisRadiusUV, irisRadius) * smoothstep(_IrisRadiusUV * 1.15, _IrisRadiusUV, irisRadius);
            float3 procedural = lerp(float3(0.93, 0.93, 0.95), float3(0.16, 0.30, 0.42), smoothstep(_IrisRadiusUV, _IrisRadiusUV * 0.9, irisRadius));
            procedural = lerp(procedural, float3(0.01, 0.01, 0.01), smoothstep(_IrisRadiusUV * 0.45, _IrisRadiusUV * 0.38, irisRadius));
            float3 albedo = lerp(procedural, iris.rgb, step(0.5, _IrisTexturePresent));

            float4 legacyIris = SampleIrisHQ(saturate(corneaUv));
            legacyIris.rgb = GradeIris(legacyIris.rgb);
            float3 sclera = tex2D(_ScleraTex, i.uv).rgb;
            float3 legacyAlbedo = lerp(sclera, legacyIris.rgb, legacyIris.a * inside * step(0.5, _IrisTexturePresent));
            albedo = lerp(albedo, legacyAlbedo, step(0.5, _EyeMode));

            float3 occlusionSample = pow(max(tex2D(_OcclusionTex, i.uv).rgb, 1e-4), _OcclusionGamma);
            float3 occlusion = lerp(_AmbientOcclColor.rgb, float3(1.0, 1.0, 1.0), occlusionSample);

            // optional own texture for the original eye (otherwise the iris texture on the mesh UVs, like the unconverted eye)
            float3 originalEye = tex2D(_OriginalEyeTex, i.uv).rgb;
            albedo = lerp(albedo, originalEye, behind * step(0.5, _OriginalEyeTexPresent));
            s.albedo = albedo * _BaseColor.rgb;
            s.ao = lerp(float3(1.0, 1.0, 1.0), occlusion, step(0.5, _OcclusionTexturePresent));
            s.sphereNormal = normal;
            s.corneaNormal = normalize(tangent * corneaTilt.x + bitangent * corneaTilt.y + normal);
            s.irisNormal = normalize(tangent * (-corneaTilt.x * 2.5) + bitangent * (-corneaTilt.y * 2.5) + normal);
            s.viewDir = viewDir;
            s.corneaMask = cornea.a;

            // ---- glow: iris only, and/or the whole eye (pulse optional)
            float pulse = _GlowPulseSpeed > 0.0 ? lerp(1.0, 0.5 + 0.5 * sin(_Time.y * _GlowPulseSpeed), _GlowPulseAmount) : 1.0;
            float irisDist = length(irisUv - 0.5);
            float irisMask = smoothstep(_IrisRadiusUV * 1.05, _IrisRadiusUV * 0.8, irisDist);
            float pupilMask = smoothstep(_IrisRadiusUV * 0.3, _IrisRadiusUV * 0.45, irisDist);
            irisMask *= lerp(1.0, pupilMask, _IrisGlowPupil) * inside;
            float3 irisGlowColor = lerp(float3(1.0, 1.0, 1.0), iris.rgb, _IrisGlowUseIrisColor) * _IrisGlowColor.rgb;
            float3 irisGlow = irisGlowColor * tex2D(_IrisGlowTex, saturate(irisUv)).rgb * irisMask * _IrisGlowStrength * step(0.5, _IrisGlow);
            float3 eyeGlowColor = lerp(float3(1.0, 1.0, 1.0), albedo, _EyeGlowUseEyeColor) * _EyeGlowColor.rgb;
            float3 eyeGlow = eyeGlowColor * tex2D(_EyeGlowTex, saturate(irisUv)).rgb * _EyeGlowStrength * step(0.5, _EyeGlow);
            s.emission = (irisGlow + eyeGlow) * pulse;
            return s;
        }

        float3 EyeDirectLight(EyeSurface s, float3 lightDir, float3 lightColor)
        {
            float nDotL = dot(s.irisNormal, lightDir);
            float wrapped = saturate(nDotL * 0.5 + 0.5);
            float diffuse = lerp(saturate(nDotL), wrapped * wrapped, step(0.5, _HalfLambert));
            float3 warp = 2.0 * tex2Dlod(_LightwarpTex, float4(clamp(diffuse, 0.02, 0.98), 0.5, 0.0, 0.0)).rgb;
            float3 diffuseColor = lerp(diffuse.xxx, warp, step(0.5, _LightwarpTexturePresent));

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

                float3 reflected = reflect(-s.viewDir, s.corneaNormal);
                float3 customEnv = texCUBElod(_EnvCube, float4(reflected, _EnvBlur)).rgb;
                float4 probeSample = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflected, _EnvBlur);
                float3 probeEnv = DecodeHDR(probeSample, unity_SpecCube0_HDR);
                float3 environment = lerp(probeEnv, customEnv, step(0.5, _HasEnvCube));
                // flat 2D reflection texture, the way SFM eye reflections usually are
                float3 vr = mul((float3x3)UNITY_MATRIX_V, reflected);
                float2 envUv;
                if (_EnvTexMode < 0.5)
                {
                    // sphere map: the whole picture wraps around the eye, centre = straight at the camera
                    float m = 2.0 * sqrt(vr.x * vr.x + vr.y * vr.y + (vr.z + 1.0) * (vr.z + 1.0) + 1e-6);
                    envUv = float2(vr.x, vr.y) / m + 0.5;
                }
                else if (_EnvTexMode < 1.5)
                {
                    // panorama (lat-long), world aligned
                    envUv = float2(atan2(reflected.x, reflected.z) * (0.5 / UNITY_PI) + 0.5, asin(clamp(reflected.y, -1.0, 1.0)) / UNITY_PI + 0.5);
                }
                else
                {
                    // screen: the picture faces the camera like a decal on the eye
                    float3 vn = mul((float3x3)UNITY_MATRIX_V, s.corneaNormal);
                    envUv = vn.xy * 0.5 + 0.5;
                }
                float3 flatEnv = tex2Dlod(_EnvTex, float4(envUv, 0.0, _EnvBlur)).rgb;
                environment = lerp(environment, flatEnv, step(0.5, _HasEnvTex));
                float facing = saturate(dot(s.sphereNormal, s.viewDir));
                environment = pow(max(environment, 0.0), _EnvContrast) + _EnvMinBrightness;
                float fresnel = lerp(1.0, 0.2 + 0.8 * pow(1.0 - facing, 4.0), _EnvFresnel);
                float envGloss = lerp(_Glossiness, 1.0, step(0.5, _EnvIgnoreGloss));
                float envMask = lerp(_ScleraGloss * _EnvOnSclera, 1.0, s.corneaMask);
                color += environment * _EnvTint.rgb * _EnvStrength * envGloss * fresnel * envMask * s.ao;
                color += s.emission;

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
    CustomEditor "SfmVrc.SfmVrcEyeShaderGUI"
}
