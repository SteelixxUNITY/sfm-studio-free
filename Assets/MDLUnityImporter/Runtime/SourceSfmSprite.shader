// Source sprites placed in an SFM session (glows, flares): always face the camera.
// Glow modes add light and fade out when something covers their centre, like Source's glow sprites.
Shader "Source/SFM Sprite"
{
    Properties
    {
        [MainTexture] _MainTex ("Sprite", 2D) = "white" {}
        [MainColor] _Color ("Colour", Color) = (1,1,1,1)
        _Size ("Size (metres)", Vector) = (0.64, 0.64, 0, 0)
        _Frames ("Frames, Columns, Rows, Frame", Vector) = (1,1,1,0)
        [Enum(None,0,FixedScreenSize,1,WorldGlow,2)] _Glow ("Glow", Float) = 0
        _ProxyRadius ("Glow Cover Radius (metres)", Float) = 0.03
        _RenderFx ("Effect", Float) = 0
        [HideInInspector] _SrcBlend ("", Float) = 1
        [HideInInspector] _DstBlend ("", Float) = 1
        [HideInInspector] _ZTest ("", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            float4 _Size, _Frames;
            float _Glow, _ProxyRadius, _RenderFx, _DstBlend;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _CameraDepthTexture_TexelSize;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            float FxAmount(float seed)
            {
                float t = _Time.y + seed;
                int fx = (int)(_RenderFx + 0.5);
                if (fx == 1) return 1.0 + 0.0627 * sin(t * 2.0);
                if (fx == 2) return 1.0 + 0.0627 * sin(t * 8.0);
                if (fx == 3) return 1.0 + 0.251 * sin(t * 2.0);
                if (fx == 4) return 1.0 + 0.251 * sin(t * 8.0);
                if (fx == 9) return sin(t * 4.0) * 20.0 < 0.0 ? 0.0 : 1.0;
                if (fx == 10) return sin(t * 16.0) * 20.0 < 0.0 ? 0.0 : 1.0;
                if (fx == 11) return sin(t * 36.0) * 20.0 < 0.0 ? 0.0 : 1.0;
                if (fx == 12) return sin(t * 2.0) + sin(t * 17.0) < 0.0 ? 0.0 : 1.0;
                if (fx == 13) return sin(t * 16.0) + sin(t * 23.0) < 0.0 ? 0.0 : 1.0;
                return 1.0;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 center = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float scale = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float3 view = mul(UNITY_MATRIX_V, float4(center, 1)).xyz;
                float grow = _Glow > 0.5 && _Glow < 1.5 ? max(-view.z, 0.01) * 0.2 : 1.0;
                float visible = 1.0;
                if (_Glow > 0.5 && _CameraDepthTexture_TexelSize.z > 16)
                {
                    // how much of a small disc around the centre is in front of the scene
                    visible = 0.0;
                    float bias = max(_ProxyRadius * scale, 0.02);
                    for (int k = 0; k < 9; k++)
                    {
                        float2 offset = k == 0 ? float2(0, 0) : float2(cos(k * 0.7853982), sin(k * 0.7853982)) * _ProxyRadius * scale;
                        float4 clip = mul(UNITY_MATRIX_P, float4(view.xy + offset, view.z, 1));
                        float4 screen = ComputeScreenPos(clip);
                        float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(screen.xy / screen.w, 0, 0)));
                        visible += step(-view.z - bias, depth) / 9.0;
                    }
                }
                view.xy += (v.uv - 0.5) * _Size.xy * scale * grow;
                o.pos = visible > 0.0 ? mul(UNITY_MATRIX_P, float4(view, 1)) : float4(0, 0, 0, 0);
                float frame = fmod(floor(_Frames.w + 0.5), max(_Frames.x, 1.0));
                float2 cell = float2(fmod(frame, _Frames.y), floor(frame / _Frames.y));
                o.uv = (cell + v.uv) / _Frames.yz;
                o.color = _Color;
                o.color.rgb *= FxAmount(frac(dot(center, float3(1.7, 2.3, 3.1))) * 10.0) * visible;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 t = tex2D(_MainTex, i.uv);
                half4 c = half4(t.rgb * i.color.rgb, t.a * i.color.a);
                if (_DstBlend < 1.5) c.rgb *= i.color.a; // additive: alpha is brightness
                return c;
            }
            ENDCG
        }
    }
}
