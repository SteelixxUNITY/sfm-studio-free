// A Source 2D skybox (skybox/<name>rt, lf, bk, ft, up, dn) as a Unity skybox material, laid out
// the way the Source engine draws it: rt = +X, lf = -X, bk = +Y, ft = -Y, up = +Z, dn = -Z in
// Source space, with the engine's per-face texture orientation. SFM Studio uses it as the
// background when it bakes a map's sky panorama.
Shader "Source/BSP Skybox 2D"
{
    Properties
    {
        [NoScaleOffset] _RtTex ("rt (Source +X)", 2D) = "grey" {}
        [NoScaleOffset] _LfTex ("lf (Source -X)", 2D) = "grey" {}
        [NoScaleOffset] _BkTex ("bk (Source +Y)", 2D) = "grey" {}
        [NoScaleOffset] _FtTex ("ft (Source -Y)", 2D) = "grey" {}
        [NoScaleOffset] _UpTex ("up (Source +Z)", 2D) = "grey" {}
        [NoScaleOffset] _DnTex ("dn (Source -Z)", 2D) = "grey" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Exposure ("Exposure", Range(0, 8)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "VRCFallback"="Hidden" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _RtTex, _LfTex, _BkTex, _FtTex, _UpTex, _DnTex;
            fixed4 _Tint;
            half _Exposure;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 direction : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Unity (x, y, z) = Source (-y, z, x).
                float3 d = float3(i.direction.z, -i.direction.x, i.direction.y);
                float3 a = abs(d);
                float2 st;
                half3 color;
                // Faces and (s, t) as in the engine's sky drawing; t points up the image.
                if (a.x >= a.y && a.x >= a.z)
                {
                    if (d.x > 0) { st = float2(-d.y, d.z) / a.x; color = tex2D(_RtTex, st * 0.5 + 0.5).rgb; }
                    else         { st = float2( d.y, d.z) / a.x; color = tex2D(_LfTex, st * 0.5 + 0.5).rgb; }
                }
                else if (a.y >= a.z)
                {
                    if (d.y > 0) { st = float2( d.x, d.z) / a.y; color = tex2D(_BkTex, st * 0.5 + 0.5).rgb; }
                    else         { st = float2(-d.x, d.z) / a.y; color = tex2D(_FtTex, st * 0.5 + 0.5).rgb; }
                }
                else
                {
                    if (d.z > 0) { st = float2(-d.y, -d.x) / a.z; color = tex2D(_UpTex, st * 0.5 + 0.5).rgb; }
                    else         { st = float2(-d.y,  d.x) / a.z; color = tex2D(_DnTex, st * 0.5 + 0.5).rgb; }
                }
                return fixed4(color * _Tint.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceBspShaderGUI"
}
