Shader "Source/EyeRefract"
{
    Properties
    {
        _ScleraTex ("Sclera / Base Texture", 2D) = "white" {}
        _IrisTex ("Iris Texture", 2D) = "white" {}
        _CorneaTex ("Cornea / Parallax Data", 2D) = "bump" {}
        _OcclusionTex ("Ambient Occlusion", 2D) = "white" {}
        _LightwarpTex ("Lightwarp", 2D) = "white" {}

        _BaseColor ("Eye Tint", Color) = (1,1,1,1)
        _FallbackScleraColor ("Fallback Sclera", Color) = (0.92,0.93,0.95,1)
        _FallbackIrisColor ("Fallback Iris", Color) = (0.12,0.20,0.28,1)
        _FallbackPupilColor ("Fallback Pupil", Color) = (0.01,0.01,0.01,1)

        _Smoothness ("Glossiness", Range(0,1)) = 0.88
        _Dilation ("Dilation", Range(0,1)) = 0.5
        _ParallaxStrength ("Parallax Strength", Range(0,2)) = 0.25
        _CorneaBumpStrength ("Cornea Bump Strength", Range(0,4)) = 0.65
        _EyeballRadius ("Eyeball Radius", Float) = 0.012
        _IrisScale ("Source Iris Scale", Float) = 1
        _IrisSize ("Iris Size", Range(0.15,8)) = 1.0
        _IrisOffset ("Iris Offset", Vector) = (0,0,0,0)
        _IrisRotation ("Iris Rotation", Float) = 0
        _IrisRadius ("Iris Radius", Range(0.08,0.49)) = 0.40
        _IrisSoftness ("Iris Edge Softness", Range(0.001,0.20)) = 0.035
        [Enum(Auto,0,Alpha,1,Radial,2,BackgroundColor,3)] _IrisMaskMode ("Iris Mask Mode", Float) = 0
        _IrisColorMaskStrength ("Iris Color Mask Strength", Range(0,2)) = 1.15
        _IrisAlphaThreshold ("Iris Alpha Threshold", Range(0,1)) = 0.03

        _IrisFresnelExponent ("Iris Fresnel Exponent", Range(0.1,16)) = 4
        _EyeLookAtCamera ("Look At Camera", Range(0,1)) = 1
        _EyeTextureMode ("Texture Mode", Float) = 0
        _IrisTexturePresent ("Iris Texture Present", Float) = 0
        _ScleraTexturePresent ("Sclera Texture Present", Float) = 0
        _CorneaTexturePresent ("Cornea Texture Present", Float) = 0
        _OcclusionTexturePresent ("AO Texture Present", Float) = 0
        _LightwarpTexturePresent ("Lightwarp Texture Present", Float) = 0
        _EyeMode ("Source Eye Mode", Float) = 0
        _HasSclera ("Has Sclera", Float) = 0
        [ToggleUI] _RaytraceSphere ("Raytrace Sphere", Float) = 1
        [ToggleUI] _SphereTexKillCombo ("Sphere Texture Kill", Float) = 0
        [Toggle] _HalfLambert ("Half Lambert", Float) = 0
        [Enum(MeshUVStable,0,EyeSphereFollow,1,Hybrid,2)] _EyeUvMode ("Eye UV Mode", Float) = 1
        _UsePerEyeControls ("Use Per-Eye Empty Controls", Float) = 0
        [HideInInspector] _IrisControl0 ("Eye Iris Control 0", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl1 ("Eye Iris Control 1", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl2 ("Eye Iris Control 2", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl3 ("Eye Iris Control 3", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl4 ("Eye Iris Control 4", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl5 ("Eye Iris Control 5", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl6 ("Eye Iris Control 6", Vector) = (0,0,1,0)
        [HideInInspector] _IrisControl7 ("Eye Iris Control 7", Vector) = (0,0,1,0)
        [HideInInspector] _EyeSphereCenterScale0 ("Eye Sphere Center/Scale 0", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale1 ("Eye Sphere Center/Scale 1", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale2 ("Eye Sphere Center/Scale 2", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale3 ("Eye Sphere Center/Scale 3", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale4 ("Eye Sphere Center/Scale 4", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale5 ("Eye Sphere Center/Scale 5", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale6 ("Eye Sphere Center/Scale 6", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereCenterScale7 ("Eye Sphere Center/Scale 7", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation0 ("Eye Sphere Rotation 0", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation1 ("Eye Sphere Rotation 1", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation2 ("Eye Sphere Rotation 2", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation3 ("Eye Sphere Rotation 3", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation4 ("Eye Sphere Rotation 4", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation5 ("Eye Sphere Rotation 5", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation6 ("Eye Sphere Rotation 6", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereRotation7 ("Eye Sphere Rotation 7", Vector) = (0,0,0,1)
        [HideInInspector] _EyeSphereValid0 ("Eye Sphere Valid 0", Vector) = (0,0,0,0)
        [HideInInspector] _EyeSphereValid1 ("Eye Sphere Valid 1", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 400
        Cull Back
        // SFM darkens eyes with ambient occlusion (see SFM_ScreenAO: bit 128).
        Stencil
        {
            Ref 128
            WriteMask 224
            Pass Replace
        }

        CGPROGRAM
        // EyeVertex feeds the baked eye data. The bind-pose eye frame (UV1-4) is carried through skinning with
        // the bind normal/tangent/position in UV5-7; meshes without them keep the old mesh-UV fallback.
        #pragma surface surf Standard fullforwardshadows addshadow vertex:EyeVertex
        #pragma target 4.0
        #include "UnityCG.cginc"

        sampler2D _ScleraTex;
        sampler2D _IrisTex;
        sampler2D _CorneaTex;
        sampler2D _OcclusionTex;
        sampler2D _LightwarpTex;

        fixed4 _BaseColor;
        fixed4 _FallbackScleraColor;
        fixed4 _FallbackIrisColor;
        fixed4 _FallbackPupilColor;

        half _Smoothness;
        half _Dilation;
        half _ParallaxStrength;
        half _CorneaBumpStrength;
        half _IrisFresnelExponent;
        half _EyeLookAtCamera;
        half _EyeTextureMode;
        half _IrisTexturePresent;
        half _ScleraTexturePresent;
        half _CorneaTexturePresent;
        half _OcclusionTexturePresent;
        half _LightwarpTexturePresent;
        half _EyeMode;
        half _HasSclera;
        half _RaytraceSphere;
        half _SphereTexKillCombo;
        half _HalfLambert;
        half _EyeUvMode;
        half _UsePerEyeControls;
        half _IrisScale;
        half _IrisSize;
        half _IrisRadius;
        half _IrisSoftness;
        half _IrisMaskMode;
        half _IrisColorMaskStrength;
        half _IrisAlphaThreshold;
        half _EyeballRadius;
        float4 _IrisOffset;
        float _IrisRotation;
        float4 _IrisControl0;
        float4 _IrisControl1;
        float4 _IrisControl2;
        float4 _IrisControl3;
        float4 _IrisControl4;
        float4 _IrisControl5;
        float4 _IrisControl6;
        float4 _IrisControl7;
        float4 _EyeSphereCenterScale0;
        float4 _EyeSphereCenterScale1;
        float4 _EyeSphereCenterScale2;
        float4 _EyeSphereCenterScale3;
        float4 _EyeSphereCenterScale4;
        float4 _EyeSphereCenterScale5;
        float4 _EyeSphereCenterScale6;
        float4 _EyeSphereCenterScale7;
        float4 _EyeSphereRotation0;
        float4 _EyeSphereRotation1;
        float4 _EyeSphereRotation2;
        float4 _EyeSphereRotation3;
        float4 _EyeSphereRotation4;
        float4 _EyeSphereRotation5;
        float4 _EyeSphereRotation6;
        float4 _EyeSphereRotation7;
        float4 _EyeSphereValid0;
        float4 _EyeSphereValid1;

        struct Input
        {
            float2 uv_ScleraTex;
            float2 uv_IrisTex;
            float2 uv_CorneaTex;
            float2 uv_OcclusionTex;
            float2 uv_LightwarpTex;

            // Baked by the MDL importer into mesh UV channels 1-4. Surface-shader Input fields do not
            // read vertex attributes by semantic, so EyeVertex copies them in explicitly.
            float4 eyeData0; // xyz = Source/model eye origin, w = radius
            float4 eyeData1; // xyz = Source/model forward, w = iris scale
            float4 eyeData2; // xyz = Source/model up, w = data valid
            float4 eyeData3; // x = Source eye index, y = iris texture width (mesh units), w = data valid
            float3 eyeBindPos; // bind-pose mesh position: its screen derivatives against worldPos give the skinning scale
            float3 worldPos;
            float3 worldNormal; INTERNAL_DATA
            float3 viewDir;
        };

        struct appdata_eye
        {
            float4 vertex : POSITION;
            float4 tangent : TANGENT;
            float3 normal : NORMAL;
            float4 texcoord : TEXCOORD0;
            float4 texcoord1 : TEXCOORD1;
            float4 texcoord2 : TEXCOORD2;
            float4 texcoord3 : TEXCOORD3;
            float4 texcoord4 : TEXCOORD4;
            float4 texcoord5 : TEXCOORD5; // bind normal, w = eye vertex
            float4 texcoord6 : TEXCOORD6; // bind tangent
            float4 texcoord7 : TEXCOORD7; // bind position
            fixed4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        inline float3 EyeVtxNormalize(float3 v, float3 fallback)
        {
            float d = dot(v, v);
            return d > 1e-12 ? v * rsqrt(d) : fallback;
        }

        // Rotation taking the bind-pose (normal, tangent) frame onto the skinned one.
        inline float3 BindToSkinned(float3 x, float3 nb, float3 tb, float3 bb, float3 n, float3 t, float3 b)
        {
            return t * dot(x, tb) + b * dot(x, bb) + n * dot(x, nb);
        }

        void EyeVertex(inout appdata_eye v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.eyeData0 = v.texcoord1;
            o.eyeData1 = v.texcoord2;
            o.eyeData2 = v.texcoord3;
            o.eyeData3 = v.texcoord4;
            o.eyeBindPos = v.texcoord7.xyz;
            if (v.texcoord5.w > 0.5)
            {
                // Skinning moved/rotated/scaled this vertex. Rebuild the eye frame in skinned mesh space:
                // xyz of eyeData0 becomes the rotated offset vertex->centre (bind units), forward/up rotate too.
                float3 nb = EyeVtxNormalize(v.texcoord5.xyz, float3(0,0,1));
                float3 tb = EyeVtxNormalize(v.texcoord6.xyz - nb * dot(v.texcoord6.xyz, nb), float3(1,0,0));
                float3 bb = cross(nb, tb);
                float3 n = EyeVtxNormalize(v.normal, float3(0,0,1));
                float3 t = EyeVtxNormalize(v.tangent.xyz - n * dot(v.tangent.xyz, n), float3(1,0,0));
                float3 b = cross(n, t);
                o.eyeData0.xyz = BindToSkinned(v.texcoord1.xyz - v.texcoord7.xyz, nb, tb, bb, n, t, b);
                o.eyeData1.xyz = BindToSkinned(v.texcoord2.xyz, nb, tb, bb, n, t, b);
                o.eyeData2.xyz = BindToSkinned(v.texcoord3.xyz, nb, tb, bb, n, t, b);
                o.eyeData3.z = 1.0; // skin-aware
            }
            else
            {
                // Older imports: the mesh-space centre does not follow skinning, so keep the mesh-UV fallback.
                o.eyeData2.w = 0.0;
                o.eyeData3.w = 0.0;
            }
        }

        inline float3 SafeNormalize(float3 v, float3 fallback)
        {
            float d = dot(v, v);
            return d > 1e-8 ? v * rsqrt(d) : fallback;
        }

        inline float2 RotateUV(float2 uv, float radians)
        {
            float s = sin(radians);
            float c = cos(radians);
            float2 d = uv - 0.5;
            return 0.5 + float2(d.x * c - d.y * s, d.x * s + d.y * c);
        }

        inline float2 ApplyIrisControls(float2 uv, float size)
        {
            float safeSize = max(0.15, size);
            uv = 0.5 + (uv - 0.5) / safeSize;
            uv = RotateUV(uv, _IrisRotation);
            uv += _IrisOffset.xy;
            return uv;
        }

        inline float RadialMask(float2 uv, float radius, float softness)
        {
            float r = length(uv - 0.5);
            float inner = max(0.001, radius - softness);
            float outer = min(0.499, radius + softness);
            return 1.0 - smoothstep(inner, outer, r);
        }

        inline float3 ProceduralIris(float2 uv)
        {
            float2 d = uv - 0.5;
            float r = length(d);
            float radial = saturate(1.0 - r / max(0.001, 0.42));
            float ring1 = exp(-pow((r - 0.23) / 0.065, 2.0));
            float ring2 = exp(-pow((r - 0.33) / 0.08, 2.0));
            float pupil = 1.0 - smoothstep(0.055, 0.095, r);
            float3 iris = _FallbackIrisColor.rgb * (0.62 + 0.38 * radial);
            iris *= 0.85 + ring1 * 0.40 + ring2 * 0.20;
            iris = lerp(iris, _FallbackPupilColor.rgb, pupil);
            return saturate(iris);
        }

        inline float IrisColorMask(fixed3 color)
        {
            // Source eye textures often store cornea noise in alpha and a beige/white field
            // around a centered iris in RGB. Compare against the image border so the whole
            // background does not get painted over the sclera.
            fixed3 corner0 = tex2D(_IrisTex, float2(0.02, 0.02)).rgb;
            fixed3 corner1 = tex2D(_IrisTex, float2(0.98, 0.02)).rgb;
            fixed3 corner2 = tex2D(_IrisTex, float2(0.02, 0.98)).rgb;
            fixed3 corner3 = tex2D(_IrisTex, float2(0.98, 0.98)).rgb;
            fixed3 background = (corner0 + corner1 + corner2 + corner3) * 0.25;
            float colorDistance = length(color - background);
            return saturate(smoothstep(0.035, 0.095, colorDistance) * _IrisColorMaskStrength);
        }

        inline float IrisAlpha(float2 uv, float4 irisSample)
        {
            float radial = RadialMask(uv, _IrisRadius, _IrisSoftness);
            float alphaSample = saturate(irisSample.a);
            float alphaMask = smoothstep(_IrisAlphaThreshold, min(1.0, _IrisAlphaThreshold + 0.12), alphaSample);
            float colorMask = IrisColorMask(irisSample.rgb);
            float autoMask = colorMask * radial;

            if (_IrisMaskMode < 0.5) return saturate(autoMask); // Auto / Source-like
            if (_IrisMaskMode < 1.5) return saturate(alphaMask * radial);
            if (_IrisMaskMode < 2.5) return radial;
            return saturate(colorMask * radial);
        }

        inline float4 GetPerEyeControl(float index)
        {
            float i = clamp(index, 0.0, 7.0);
            if (i < 0.5) return _IrisControl0;
            if (i < 1.5) return _IrisControl1;
            if (i < 2.5) return _IrisControl2;
            if (i < 3.5) return _IrisControl3;
            if (i < 4.5) return _IrisControl4;
            if (i < 5.5) return _IrisControl5;
            if (i < 6.5) return _IrisControl6;
            return _IrisControl7;
        }

        inline float4 GetEyeSphereCenterScale(float index)
        {
            float i = clamp(index, 0.0, 7.0);
            if (i < 0.5) return _EyeSphereCenterScale0;
            if (i < 1.5) return _EyeSphereCenterScale1;
            if (i < 2.5) return _EyeSphereCenterScale2;
            if (i < 3.5) return _EyeSphereCenterScale3;
            if (i < 4.5) return _EyeSphereCenterScale4;
            if (i < 5.5) return _EyeSphereCenterScale5;
            if (i < 6.5) return _EyeSphereCenterScale6;
            return _EyeSphereCenterScale7;
        }

        inline float4 GetEyeSphereRotation(float index)
        {
            float i = clamp(index, 0.0, 7.0);
            if (i < 0.5) return _EyeSphereRotation0;
            if (i < 1.5) return _EyeSphereRotation1;
            if (i < 2.5) return _EyeSphereRotation2;
            if (i < 3.5) return _EyeSphereRotation3;
            if (i < 4.5) return _EyeSphereRotation4;
            if (i < 5.5) return _EyeSphereRotation5;
            if (i < 6.5) return _EyeSphereRotation6;
            return _EyeSphereRotation7;
        }

        inline float GetEyeSphereValid(float index)
        {
            float i = clamp(index, 0.0, 7.0);
            if (i < 0.5) return _EyeSphereValid0.x;
            if (i < 1.5) return _EyeSphereValid0.y;
            if (i < 2.5) return _EyeSphereValid0.z;
            if (i < 3.5) return _EyeSphereValid0.w;
            if (i < 4.5) return _EyeSphereValid1.x;
            if (i < 5.5) return _EyeSphereValid1.y;
            if (i < 6.5) return _EyeSphereValid1.z;
            return _EyeSphereValid1.w;
        }

        inline void TryEyeSphereCandidate(float3 worldPosition, float valid, float4 centerRadius,
                                          float index, inout float nearestIndex,
                                          inout float nearestDistance)
        {
            if (valid < 0.5) return;
            float3 toEye = worldPosition - centerRadius.xyz;
            float distanceToEye = dot(toEye, toEye);
            float radius = max(centerRadius.w, 0.0001);
            if (distanceToEye < nearestDistance && distanceToEye < radius * radius * 2.25)
            {
                nearestDistance = distanceToEye;
                nearestIndex = index;
            }
        }

        inline float FindNearestEyeSphere(float3 worldPosition)
        {
            float nearestIndex = -1.0;
            float nearestDistance = 1e20;
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid0.x, _EyeSphereCenterScale0, 0.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid0.y, _EyeSphereCenterScale1, 1.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid0.z, _EyeSphereCenterScale2, 2.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid0.w, _EyeSphereCenterScale3, 3.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid1.x, _EyeSphereCenterScale4, 4.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid1.y, _EyeSphereCenterScale5, 5.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid1.z, _EyeSphereCenterScale6, 6.0, nearestIndex, nearestDistance);
            TryEyeSphereCandidate(worldPosition, _EyeSphereValid1.w, _EyeSphereCenterScale7, 7.0, nearestIndex, nearestDistance);
            return nearestIndex;
        }

        inline float4x4 MakeWorldToEye(float3 centerWS, float3 eyeRightWS, float3 eyeUpWS,
                                      float3 eyeForwardWS, float worldScale)
        {
            float invScale = rcp(max(worldScale, 0.0001));
            return float4x4(
                eyeRightWS.x * invScale, eyeRightWS.y * invScale, eyeRightWS.z * invScale, -dot(eyeRightWS, centerWS) * invScale,
                eyeUpWS.x * invScale, eyeUpWS.y * invScale, eyeUpWS.z * invScale, -dot(eyeUpWS, centerWS) * invScale,
                eyeForwardWS.x * invScale, eyeForwardWS.y * invScale, eyeForwardWS.z * invScale, -dot(eyeForwardWS, centerWS) * invScale,
                0.0, 0.0, 0.0, 1.0);
        }

        inline float2 ProjectIrisToEye(float3 hitEye, float eyeRadius)
        {
            // The Blender node graph projects the sphere hit in the eye's local frame. Using
            // camera-right/up here would pin the iris to the screen as the head turns.
            return 0.5 + hitEye.xy / max(2.0 * eyeRadius, 0.0001);
        }

        inline float3 SphereIrisUV(float4x4 worldToEye, float eyeRadius,
                                   float3 rayOriginWS, float3 rayDirWS,
                                   out float hitValid)
        {
            float3 rayOriginEye = mul(worldToEye, float4(rayOriginWS, 1.0)).xyz;
            float3 rayDirEye = mul((float3x3)worldToEye, rayDirWS);
            float a = max(dot(rayDirEye, rayDirEye), 1e-8);
            float b = dot(rayOriginEye, rayDirEye);
            float c = dot(rayOriginEye, rayOriginEye) - eyeRadius * eyeRadius;
            float h = b * b - a * c;
            float safeH = sqrt(max(h, 0.0));
            float t = (-b - safeH) / a;
            float tFar = (-b + safeH) / a;
            t = t > 0.00001 ? t : tFar;
            hitValid = step(0.00001, h) * step(0.00001, t);

            float3 hitEye = rayOriginEye + rayDirEye * t;
            float3 hitNormalEye = SafeNormalize(hitEye / max(eyeRadius, 0.0001), -rayDirEye);
            float frontMask = smoothstep(0.0, 0.12,
                dot(hitNormalEye, -SafeNormalize(rayDirEye, float3(0,0,1))));
            return float3(ProjectIrisToEye(hitEye, eyeRadius), frontMask);
        }

        inline float3 RotateByQuaternion(float3 value, float4 rotation)
        {
            return value + 2.0 * cross(rotation.xyz,
                cross(rotation.xyz, value) + rotation.w * value);
        }

        inline float3 SphereIrisUVFollow(float4 centerScale, float4 rotation, float eyeRadius,
                                        float3 rayOriginWS, float3 rayDirWS, out float hitValid)
        {
            float4 inverseRotation = float4(-rotation.xyz, rotation.w);
            // Empty-frame radii are Unity scene units. Keeping the solve in world units
            // means a scaled character root does not silently shrink the eye sphere.
            float3 rayOriginEye = RotateByQuaternion(rayOriginWS - centerScale.xyz, inverseRotation);
            float3 rayDirEye = RotateByQuaternion(rayDirWS, inverseRotation);
            float a = max(dot(rayDirEye, rayDirEye), 1e-8);
            float b = dot(rayOriginEye, rayDirEye);
            float c = dot(rayOriginEye, rayOriginEye) - eyeRadius * eyeRadius;
            float h = b * b - a * c;
            float safeH = sqrt(max(h, 0.0));
            float t = (-b - safeH) / a;
            float tFar = (-b + safeH) / a;
            t = t > 0.00001 ? t : tFar;
            hitValid = step(0.00001, h) * step(0.00001, t);

            float3 hitEye = rayOriginEye + rayDirEye * t;
            float3 hitNormalEye = SafeNormalize(hitEye / max(eyeRadius, 0.0001), -rayDirEye);
            float frontMask = smoothstep(0.0, 0.12,
                dot(hitNormalEye, -SafeNormalize(rayDirEye, float3(0,0,1))));
            return float3(ProjectIrisToEye(hitEye, eyeRadius), frontMask);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float eyeValid = step(0.5, IN.eyeData2.w);
            float sourceEyeIndexValid = eyeValid * step(0.5, IN.eyeData3.w);
            float eyeIndex = sourceEyeIndexValid > 0.5
                ? clamp(IN.eyeData3.x, 0.0, 7.0)
                : FindNearestEyeSphere(IN.worldPos);
            bool hasDrivenEyeFrame = _UsePerEyeControls > 0.5 && eyeIndex >= 0.0 &&
                                     GetEyeSphereValid(eyeIndex) > 0.5;
            float3 eyeForwardOS = SafeNormalize(IN.eyeData1.xyz, float3(0,0,1));
            float3 eyeUpOS = SafeNormalize(IN.eyeData2.xyz, float3(0,1,0));
            float3 eyeRightOS = SafeNormalize(cross(eyeUpOS, eyeForwardOS), float3(1,0,0));

            float3 nWS = SafeNormalize(WorldNormalVector(IN, float3(0,0,1)), float3(0,0,1));
            float3 viewWS = SafeNormalize(_WorldSpaceCameraPos - IN.worldPos, float3(0,0,1));
            float3 rayDirWS = SafeNormalize(IN.worldPos - _WorldSpaceCameraPos, -viewWS);

            float3 eyeForwardWS = SafeNormalize(mul((float3x3)unity_ObjectToWorld, eyeForwardOS), float3(0,0,1));
            float3 eyeUpWS = SafeNormalize(mul((float3x3)unity_ObjectToWorld, eyeUpOS), float3(0,1,0));
            float3 eyeRightWS = SafeNormalize(cross(eyeUpWS, eyeForwardWS), float3(1,0,0));
            if (hasDrivenEyeFrame)
            {
                float4 eyeFrameRotation = GetEyeSphereRotation(eyeIndex);
                eyeRightWS = SafeNormalize(RotateByQuaternion(float3(1,0,0), eyeFrameRotation), eyeRightWS);
                eyeUpWS = SafeNormalize(RotateByQuaternion(float3(0,1,0), eyeFrameRotation), eyeUpWS);
                eyeForwardWS = SafeNormalize(RotateByQuaternion(float3(0,0,1), eyeFrameRotation), eyeForwardWS);
            }

            float sourceRadius = max(IN.eyeData0.w, 0.0001);
            float fallbackRadius = max(_EyeballRadius, 0.0001);
            float eyeRadius = lerp(fallbackRadius, sourceRadius, eyeValid);
            float objectScale = max(0.0001, length(mul((float3x3)unity_ObjectToWorld, eyeForwardOS)));
            float3 sourceCenterWS = mul(unity_ObjectToWorld, float4(IN.eyeData0.xyz, 1)).xyz;
            if (IN.eyeData3.z > 0.5)
            {
                // Skin-aware: eyeData0.xyz is the vertex->centre offset already rotated by skinning (bind units).
                // The total scale (bone scale x object scale) is world distance per bind distance on screen.
                float worldStep = length(ddx(IN.worldPos)) + length(ddy(IN.worldPos));
                float bindStep = length(ddx(IN.eyeBindPos)) + length(ddy(IN.eyeBindPos));
                float skinScale = bindStep > 1e-9 ? worldStep / bindStep : objectScale;
                float3 offsetDirWS = mul((float3x3)unity_ObjectToWorld, IN.eyeData0.xyz) / objectScale;
                sourceCenterWS = IN.worldPos + offsetDirWS * skinScale;
                objectScale = max(0.0001, skinScale);
            }
            float3 inferredCenterWS = IN.worldPos - nWS * eyeRadius * objectScale;
            float3 eyeCenterWS = lerp(inferredCenterWS, sourceCenterWS, eyeValid);

            // Eye Sphere Follow is the default because it maps the iris in eye space instead
            // of inheriting stretching from the mesh UVs. The property-block transform follows
            // the eye bone; the object-space basis is a fallback for unrigged eye meshes.
            float hitValid = 0.0;
            float3 spherical;
            bool hasSphereFrame = hasDrivenEyeFrame || eyeValid > 0.5;
            if (hasDrivenEyeFrame)
            {
                float4 centerScale = GetEyeSphereCenterScale(eyeIndex);
                float4 eyeRotation = GetEyeSphereRotation(eyeIndex);
                eyeRadius = max(centerScale.w, 0.0001);
                spherical = SphereIrisUVFollow(centerScale, eyeRotation, eyeRadius,
                    _WorldSpaceCameraPos, rayDirWS, hitValid);
            }
            else if (eyeValid > 0.5)
            {
                float4x4 worldToEye = MakeWorldToEye(eyeCenterWS, eyeRightWS, eyeUpWS,
                                                     eyeForwardWS, objectScale);
                spherical = SphereIrisUV(worldToEye, eyeRadius, _WorldSpaceCameraPos,
                                         rayDirWS, hitValid);
            }
            else
            {
                spherical = float3(IN.uv_IrisTex, 0.0);
                hitValid = 0.0;
            }
            // Source's iris projection: the iris texture spans 1 / iris_scale + zoffset units across the
            // eye (importer-baked, mesh units). Without it, fall back to the eyeball diameter.
            float irisWidthOS = eyeValid > 0.5 ? IN.eyeData3.y : 0.0;
            float irisWidthWS = irisWidthOS * objectScale;
            // eye_refract_ps2x: the iris is sampled at corneaUv * 0.5 + 0.25, i.e. half the projection's
            // spread, so EyeRefract irises are twice the size of the plain projection ("Eyes" are not).
            float irisSpread = _EyeMode < 0.5 ? 0.5 : 1.0;
            if (irisWidthOS > 0.0 && hasSphereFrame)
            {
                float frameRadius = hasDrivenEyeFrame ? eyeRadius : eyeRadius; // radius the ray path projected with
                float widthInFrame = hasDrivenEyeFrame ? irisWidthWS : irisWidthOS;
                spherical.xy = 0.5 + (spherical.xy - 0.5) * (2.0 * frameRadius) / max(widthInFrame, 1e-5) * irisSpread;
            }
            float sphereWeight = 0.0;
            if (_RaytraceSphere > 0.5 && _EyeUvMode >= 0.5 && hasSphereFrame)
            {
                if (_EyeUvMode < 1.5) sphereWeight = hitValid;
                else sphereWeight = 0.5 * hitValid;
            }
            else if (_RaytraceSphere < 0.5 && hasSphereFrame)
            {
                // Source eyes without $raytracesphere still never use the mesh UVs: the vertex shader
                // projects the iris from the eyeball frame (irisU / irisV texgen). Same projection as
                // the ray-traced path, taken at the surface point instead of a sphere hit.
                float3 surfaceEye;
                if (hasDrivenEyeFrame)
                {
                    float4 frameCenter = GetEyeSphereCenterScale(eyeIndex);
                    float4 frameRotation = GetEyeSphereRotation(eyeIndex);
                    surfaceEye = RotateByQuaternion(IN.worldPos - frameCenter.xyz,
                        float4(-frameRotation.xyz, frameRotation.w));
                }
                else
                {
                    surfaceEye = mul(MakeWorldToEye(eyeCenterWS, eyeRightWS, eyeUpWS, eyeForwardWS, objectScale),
                        float4(IN.worldPos, 1.0)).xyz;
                }
                float planarWidth = hasDrivenEyeFrame ? irisWidthWS : irisWidthOS;
                spherical = float3(planarWidth > 0.0
                    ? 0.5 + surfaceEye.xy / max(planarWidth, 1e-5) * irisSpread
                    : ProjectIrisToEye(surfaceEye, eyeRadius), 1.0);
                hitValid = 1.0;
                sphereWeight = 1.0;
            }
            if (_SphereTexKillCombo > 0.5 && eyeValid > 0.5 &&
                _RaytraceSphere > 0.5 && _EyeUvMode >= 0.5 && hitValid < 0.5)
                clip(-1);
            float2 irisUv = lerp(IN.uv_IrisTex, spherical.xy, sphereWeight);

            // with Source's iris width the projection is already to scale
            float sourceIrisScale = irisWidthOS > 0.0 ? 1.0 : max(0.1, IN.eyeData1.w);
            float effectiveIrisSize = max(0.15, _IrisSize * _IrisScale * (irisWidthOS > 0.0 ? 1.0 : max(0.5, sourceIrisScale)));
            float2 materialOffset = _IrisOffset.xy;
            float materialRotation = _IrisRotation;
            if (_UsePerEyeControls > 0.5 && eyeIndex >= 0.0 &&
                (sourceEyeIndexValid > 0.5 || GetEyeSphereValid(eyeIndex) > 0.5))
            {
                float4 perEye = GetPerEyeControl(eyeIndex);
                // Per-eye values are deltas from the material settings, so material inspector
                // offsets and rotations continue to work when the rig is active.
                materialOffset += perEye.xy;
                effectiveIrisSize *= max(0.05, perEye.z);
                materialRotation += perEye.w;
            }
            float dilationScale = lerp(1.08, 0.76, saturate(_Dilation));
            effectiveIrisSize *= dilationScale;
            irisUv = 0.5 + (irisUv - 0.5) / max(0.15, effectiveIrisSize);
            irisUv = RotateUV(irisUv, materialRotation);
            irisUv += materialOffset;
            irisUv = clamp(irisUv, -0.25, 1.25);

            fixed4 scleraSample = _ScleraTexturePresent > 0.5
                ? tex2D(_ScleraTex, IN.uv_ScleraTex)
                : fixed4(_FallbackScleraColor.rgb, 1.0);

            float2 sampleUv = saturate(irisUv);
            fixed4 irisSample = _IrisTexturePresent > 0.5
                ? tex2D(_IrisTex, sampleUv)
                : fixed4(0,0,0,0);
            float irisMask = _IrisTexturePresent > 0.5
                ? IrisAlpha(sampleUv, irisSample)
                : RadialMask(sampleUv, _IrisRadius, _IrisSoftness);
            if (_RaytraceSphere > 0.5 && _EyeUvMode >= 0.5 && hasSphereFrame)
                irisMask *= hitValid;

            // For the legacy Eyes shader, the basetexture is a complete eye image. EyeRefract
            // is kept separate so its iris remains controllable and does not get hidden by the
            // white background of a source iris texture.
            float legacyMode = step(0.5, _EyeMode);
            fixed3 eyeColor;
            if (legacyMode > 0.5)
            {
                eyeColor = scleraSample.rgb;
                if (_IrisTexturePresent > 0.5)
                    eyeColor = lerp(eyeColor, irisSample.rgb, irisMask);
            }
            else
            {
                eyeColor = scleraSample.rgb;
                if (_IrisTexturePresent > 0.5)
                    eyeColor = lerp(eyeColor, irisSample.rgb, irisMask);
                else
                    eyeColor = lerp(eyeColor, ProceduralIris(irisUv), irisMask);
            }

            float eyeViewX = dot(viewWS, eyeRightWS);
            float eyeViewY = dot(viewWS, eyeUpWS);
            float eyeViewZ = dot(viewWS, eyeForwardWS);
            float2 parallaxOffset = float2(eyeViewX, eyeViewY) /
                max(abs(eyeViewZ), 0.2) * (_ParallaxStrength * 0.035);
            float2 corneaUv = lerp(IN.uv_CorneaTex,
                saturate(spherical.xy + parallaxOffset), sphereWeight);
            fixed4 corneaSample = _CorneaTexturePresent > 0.5
                ? tex2D(_CorneaTex, corneaUv)
                : fixed4(0.5, 0.5, 1.0, 1.0);
            float corneaNoise = _IrisTexturePresent > 0.5
                ? tex2D(_IrisTex, saturate(sampleUv + parallaxOffset)).a
                : 0.5;
            float3 tangentNormal = float3(
                (corneaSample.r - 0.5) * _CorneaBumpStrength * 0.5 + (corneaNoise - 0.5) * _ParallaxStrength * 0.035,
                -(corneaSample.g - 0.5) * _CorneaBumpStrength * 0.5 + (corneaNoise - 0.5) * _ParallaxStrength * 0.035,
                1.0);
            o.Normal = SafeNormalize(tangentNormal, float3(0,0,1));

            float3 finalNormalWS = SafeNormalize(WorldNormalVector(IN, o.Normal), nWS);
            float fresnel = pow(1.0 - saturate(dot(viewWS, finalNormalWS)), max(0.1, _IrisFresnelExponent));
            float specularBoost = 0.06 + fresnel * 0.82;
            float corneaSpec = _CorneaTexturePresent > 0.5
                ? saturate(sqrt(max(0.0, corneaSample.b)) * 2.09)
                : 1.0;

            fixed3 warp = fixed3(1,1,1);
            if (_LightwarpTexturePresent > 0.5)
            {
                float lightN = saturate(dot(finalNormalWS, SafeNormalize(_WorldSpaceLightPos0.xyz, float3(0,1,0))));
                warp = tex2D(_LightwarpTex, float2(lightN, 0.5)).rgb;
            }

            fixed3 ao = fixed3(1,1,1);
            if (_OcclusionTexturePresent > 0.5)
            {
                fixed3 aoSample = tex2D(_OcclusionTex, IN.uv_OcclusionTex).rgb;
                ao = lerp(float3(1,1,1), aoSample, 0.35);
            }

            fixed3 finalColor = eyeColor * _BaseColor.rgb * ao;
            finalColor *= lerp(float3(1,1,1), warp, 0.25);
            finalColor = lerp(finalColor, finalColor * 1.08, irisMask * 0.35);
            finalColor += specularBoost * corneaSpec * 0.08;

            if (_HalfLambert > 0.5)
            {
                float h = dot(finalNormalWS, SafeNormalize(_WorldSpaceLightPos0.xyz, float3(0,1,0)));
                h = h * 0.5 + 0.5;
                finalColor *= h;
            }

            o.Albedo = saturate(finalColor);
            o.Metallic = 0;
            o.Smoothness = saturate(_Smoothness + fresnel * 0.12);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
    CustomEditor "MdlUnityImporter.SourceEyeRefractShaderGUI"
}
