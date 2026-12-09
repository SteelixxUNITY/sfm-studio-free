Shader "Source/SourceParticle"
{
    Properties
    {
        _MainTex ("Particle Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _VertexColor ("Use Particle Vertex Color", Float) = 1
        _VertexAlpha ("Use Particle Vertex Alpha", Float) = 1
        _ParticleIntensity ("Particle Intensity", Range(0,8)) = 1
        _HighlightCompression ("Highlight Compression", Range(0,1)) = 0.18
        _ProceduralFallbackMode ("Procedural Fallback", Float) = 0
        _MaxSize ("Maximum Screen Size", Float) = 0.2
        _ParticleSheetGrid ("Particle Sheet Grid", Vector) = (1,1,0,0)
        _ParticleSystemSheetEnabled ("Particle System Sheet Enabled", Float) = 0
        _FlipbookEnabled ("VMT Flipbook Enabled", Float) = 0
        _SrcBlend ("Source Blend", Float) = 5
        _DstBlend ("Destination Blend", Float) = 10
        _ZWrite ("Z Write", Float) = 0
        _Cull ("Cull", Float) = 0
        _Mode ("Rendering Mode", Float) = 2
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Cull [_Cull]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _VertexColor;
            float _VertexAlpha;
            float _ParticleIntensity;
            float _HighlightCompression;
            float _ProceduralFallbackMode;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, i.uv);
                if (_ProceduralFallbackMode > 0.5)
                {
                    float2 p = i.uv * 2.0 - 1.0;
                    float radius = length(p);
                    float softCircle = saturate((1.0 - radius) * 5.0);
                    float glow = exp(-radius * radius * 4.5);
                    float alpha = softCircle * softCircle;
                    if (_ProceduralFallbackMode > 1.5 && _ProceduralFallbackMode < 2.5)
                    {
                        float edge = saturate((1.0 - abs(p.y)) * 5.0);
                        alpha = edge * edge * saturate(1.0 - abs(p.x) * 0.18);
                        glow = edge;
                    }
                    else if (_ProceduralFallbackMode > 2.5)
                    {
                        float flare = saturate(1.0 - abs(p.x) * 0.65) * saturate(1.0 - abs(p.y) * 0.65);
                        alpha = max(alpha, flare * 0.45);
                        glow = max(glow, flare);
                    }
                    texel.rgb = 1.0;
                    texel.a = max(alpha, glow * 0.35);
                }

                fixed4 color = texel * _Color;
                if (_VertexColor > 0.5) color.rgb *= i.color.rgb;
                if (_VertexAlpha > 0.5) color.a *= i.color.a;

                color.rgb *= max(0.0, _ParticleIntensity);
                color.rgb = color.rgb / (1.0 + color.rgb * max(0.0, _HighlightCompression));
                color.a = saturate(color.a);
                return color;
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "MdlUnityImporter.SourceParticleStudioGUI"
}
