// Source "Refract" materials used on particles (heat haze, shockwave ripples).
// Distorts what is behind the particle with the sprite-sheet normal map, scaled by particle alpha.
Shader "Source/SpriteCardRefract"
{
    Properties
    {
        [NoScaleOffset] _NormalMap ("$normalmap / $bumpmap", 2D) = "gray" {}
        [Enum(Normal,0,Rotate 90,1,Rotate 180,2,Rotate 270,3)] _TextureRotation ("Texture Orientation", Float) = 0
        [Enum(Auto,0,Source Texel Size,1,Stretch Along Rope,2,Repeat Every N Units,3)] _RopeTextureMode ("Rope Texture Mapping", Float) = 0
        _RopeRepeatUnits ("Rope Texture Repeat (Source units)", Float) = 100
        _RefractAmount ("$refractamount", Float) = 0.05
        _RefractTint ("$refracttint", Color) = (1,1,1,1)
        _RefractStrength ("Distortion strength multiplier (Unity)", Float) = 1
        _RefractMaxOffset ("Max distortion (fraction of screen)", Range(0.01, 1)) = 0.2
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
        [HideInInspector] _SourceUnitScale ("Unity meters per Source unit", Float) = 0.01
    }

    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }

        GrabPass { "_SourceRefractGrab" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _NormalMap;
            sampler2D _SourceRefractGrab;
            float _RefractAmount, _RefractStrength, _RefractMaxOffset;
            fixed4 _RefractTint;
            float _BlendFrames;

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
                float blend : TEXCOORD1;
                float4 grabPos : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex, 1.0)).xyz;
                float2 corner = v.uv2.xy;
                float mode = v.uv2.z;
                float radius = v.uv3.x;
                float3 cameraPos = _WorldSpaceCameraPos;
                if (mode < 1.5)
                {
                    float s, c;
                    sincos(v.uv3.y, s, c);
                    float2 rc = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    if (mode > 0.5)
                    {
                        up = float3(0, 1, 0);
                        float3 toCamera = cameraPos - world;
                        toCamera.y = 0;
                        float len = length(toCamera);
                        toCamera = len > 1e-5 ? toCamera / len : UNITY_MATRIX_V[2].xyz;
                        right = normalize(cross(toCamera, up));
                    }
                    world += (right * rc.x + up * rc.y) * radius;
                }
                else if (mode > 2.5)
                {
                    float3 side = cross(v.uv4.xyz, normalize(cameraPos - world));
                    float len = length(side);
                    side = len > 1e-5 ? side / len : UNITY_MATRIX_V[0].xyz;
                    world += side * corner.x * radius;
                }
                o.pos = UnityWorldToClipPos(world);
                o.color = v.color;
                o.uv = v.uv0;
                o.blend = v.uv2.w;
                o.grabPos = ComputeGrabScreenPos(o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float b = _BlendFrames > 0.5 ? i.blend : 0.0;
                float4 n = lerp(tex2D(_NormalMap, i.uv.xy), tex2D(_NormalMap, i.uv.zw), b);
                // Source refract normal maps keep a mask in alpha (0 = no distortion, e.g. the sprite's border).
                // They are imported as linear textures (not Unity normal maps) so the mask survives.
                float2 normalXY = n.rg * 2.0 - 1.0;
                float2 offset = normalXY * n.a * _RefractAmount * _RefractStrength * i.color.a;
                float len = length(offset);
                if (len > _RefractMaxOffset) offset *= _RefractMaxOffset / len;
                float2 uv = i.grabPos.xy / max(i.grabPos.w, 1e-5) + offset;
                half4 scene = tex2D(_SourceRefractGrab, uv);
                half3 tint = _RefractTint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                tint = GammaToLinearSpace(tint);
                #endif
                scene.rgb *= lerp(half3(1, 1, 1), tint, i.color.a);
                return half4(scene.rgb, 1.0);
            }
            ENDCG
        }
    }

    FallBack Off
    CustomEditor "MdlUnityImporter.SourceSpriteCardShaderGUI"
}
