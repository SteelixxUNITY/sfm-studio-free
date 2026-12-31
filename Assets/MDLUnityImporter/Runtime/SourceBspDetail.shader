// Detail props of an imported Source map: grass and small plants drawn as camera-facing cards, lit by the light VRAD baked
// for each one, swaying a little and shrinking away at the detail distance (cl_detaildist / cl_detailfade).
Shader "Source/BSP Detail"
{
    Properties
    {
        [MainTexture] _MainTex ("Detail Sprites", 2D) = "white" {}
        _Cutoff ("Alpha Test", Range(0,1)) = 0.35
        _Distance ("Visible Up To (metres)", Float) = 24
        _Fade ("Fade Over (metres)", Float) = 6
        _Sway ("Sway (metres)", Range(0, 0.3)) = 0.04
        _Brightness ("Brightness", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "DisableBatching"="True" "VRCFallback"="Hidden" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half _Cutoff, _Brightness;
            float _Distance, _Fade, _Sway;
            float4 _SourceBspWorldGrade;

            struct appdata
            {
                float4 vertex : POSITION;    // foot of the card (or the corner itself for fixed cards)
                float2 uv : TEXCOORD0;
                float3 corner : TEXCOORD1;   // xy corner offset, z: 0 fixed, 1 faces the camera, 2 faces it but stays upright
                float4 light : TEXCOORD2;    // rgb baked light, a sway
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 toCamera = _WorldSpaceCameraPos - world;
                float size = saturate((_Distance - length(toCamera)) / max(_Fade, 0.01));
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                if (v.corner.z > 0.5)
                {
                    float3 up = v.corner.z > 1.5 ? float3(0, 1, 0) : UNITY_MATRIX_V[1].xyz;
                    float3 right = normalize(cross(up, toCamera + float3(1e-5, 0, 0)));
                    world += (right * v.corner.x + up * v.corner.y) * size * scale;
                }
                world.xz += sin(_Time.y * float2(1.3, 1.1) + world.zx * 0.7) * _Sway * v.light.a * saturate(v.corner.y * 2.0);
                o.pos = size > 0.0 ? mul(UNITY_MATRIX_VP, float4(world, 1)) : float4(0, 0, 0, 0);
                o.uv = v.uv;
                o.light = v.light.rgb * _Brightness * (_SourceBspWorldGrade.w > 0.5 ? _SourceBspWorldGrade.rgb : float3(1, 1, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv);
                clip(c.a - _Cutoff);
                c.rgb *= i.light;
                c.a = 1;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
