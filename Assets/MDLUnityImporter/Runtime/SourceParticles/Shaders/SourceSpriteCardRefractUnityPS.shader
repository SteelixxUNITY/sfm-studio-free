// Source "Refract" particle distortion for Unity's own ParticleSystem (used by "Convert to Unity Particle System").
// Vertex streams: Position, Color, UV (xy = frame, zw = next frame), AnimBlend.
Shader "Source/SpriteCardRefract (Unity Particle System)"
{
    Properties
    {
        [NoScaleOffset] _NormalMap ("$normalmap (linear, mask in alpha)", 2D) = "gray" {}
        _RefractAmount ("$refractamount", Float) = 0.05
        _RefractTint ("$refracttint", Color) = (1,1,1,1)
        _RefractStrength ("Distortion strength multiplier", Float) = 1
        _RefractMaxOffset ("Max distortion (fraction of screen)", Range(0.01, 1)) = 0.2
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
    }

    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }

        GrabPass { "_SourceRefractGrabPS" }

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
            sampler2D _SourceRefractGrabPS;
            float _RefractAmount, _RefractStrength, _RefractMaxOffset, _BlendFrames;
            fixed4 _RefractTint;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                float blend : TEXCOORD1;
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
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.blend = v.blend;
                o.grabPos = ComputeGrabScreenPos(o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float b = _BlendFrames > 0.5 ? i.blend : 0.0;
                float4 n = lerp(tex2D(_NormalMap, i.uv.xy), tex2D(_NormalMap, i.uv.zw), b);
                float2 offset = (n.rg * 2.0 - 1.0) * n.a * _RefractAmount * _RefractStrength * i.color.a;
                float len = length(offset);
                if (len > _RefractMaxOffset) offset *= _RefractMaxOffset / len;
                half4 scene = tex2D(_SourceRefractGrabPS, i.grabPos.xy / max(i.grabPos.w, 1e-5) + offset);
                half3 tint = _RefractTint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                tint = GammaToLinearSpace(tint);
                #endif
                scene.rgb *= lerp(half3(1, 1, 1), tint, i.color.a * n.a);
                return half4(scene.rgb, 1.0);
            }
            ENDCG
        }
    }

    FallBack Off
    CustomEditor "MdlUnityImporter.SourceSpriteCardShaderGUI"
}
