// For SfmBeamShadow.cs. Pass 1 + 2 draw nothing but make Unity render the light's shadow map; pass "COPY" saves that map for the beam.
Shader "Hidden/SFM/Beam Shadow"
{
    SubShader
    {
        Tags { "Queue"="AlphaTest+49" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "COPY"
            Tags { "LightMode"="Never" }
            Cull Off ZTest Always ZWrite On ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D_float _SfmShadowSource;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (uint id : SV_VertexID)
            {
                v2f o;
                float2 uv = float2((id << 1) & 2, id & 2);
                o.pos = float4(uv * 2 - 1, 0, 1);
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                o.uv = uv;
                return o;
            }
            float frag (v2f i) : SV_Depth { return tex2Dlod(_SfmShadowSource, float4(i.uv, 0, 0)).r; }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Front ZTest Always ZWrite Off ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert (float4 v : POSITION) : SV_POSITION { return float4(2, 2, 2, 1); }
            fixed4 frag () : SV_Target { return 0; }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Cull Front ZTest Always ZWrite Off ColorMask 0 Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; UNITY_SHADOW_COORDS(1) };
            v2f vert (appdata v) { v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o); o.pos = float4(2, 2, 2, 1); return o; }
            fixed4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION(a, i, i.world); return a; }
            ENDCG
        }
    }
    Fallback Off
}
