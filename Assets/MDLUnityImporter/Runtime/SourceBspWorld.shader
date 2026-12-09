// World brushes and displacement terrain of an imported Source BSP map.
// Lighting comes from the map's own baked Source lightmaps (UV2), so the world costs one
// texture lookup per pixel and real-time lights never touch it: they are kept for characters
// and props. Blend materials (WorldVertexTransition) mix two textures by the displacement's
// painted vertex alpha, with the optional $blendmodulatetexture edge.
Shader "Source/BSP World"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Texture ($basetexture)", 2D) = "white" {}
        [MainColor] _Color ("Tint ($color)", Color) = (1,1,1,1)
        _MainTex2 ("Blend Texture ($basetexture2)", 2D) = "white" {}
        _Color2 ("Blend Tint", Color) = (1,1,1,1)
        _BlendModulate ("Blend Modulate ($blendmodulatetexture)", 2D) = "black" {}
        [Toggle] _HasBlend ("Two-Texture Blend", Float) = 0
        [Toggle] _HasModulate ("Use Blend Modulate", Float) = 0
        [NoScaleOffset] _Lightmap ("Source Lightmap (UV2)", 2D) = "white" {}
        _LightmapScale ("Lightmap Brightness", Range(0, 4)) = 1
        _SelfIllum ("Self Illumination (base alpha)", Range(0, 1)) = 0
        _Cutoff ("Alpha Test Reference", Range(0,1)) = 0.5
        [Enum(Opaque,0,AlphaTest,1,Translucent,2,Additive,3)] _Mode ("Blend Mode", Float) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        [HideInInspector] _OffsetFactor ("Depth Offset Factor", Float) = 0
        [HideInInspector] _OffsetUnits ("Depth Offset Units", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="Unlit" }
        LOD 100

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_Cull]
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Offset [_OffsetFactor], [_OffsetUnits]

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex, _MainTex2, _BlendModulate, _Lightmap;
            float4 _MainTex_ST, _MainTex2_ST, _BlendModulate_ST;
            fixed4 _Color, _Color2;
            half _HasBlend, _HasModulate, _LightmapScale, _SelfIllum, _Cutoff, _Mode;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;     // xy base, zw blend texture
                float4 uv2 : TEXCOORD1;    // xy lightmap, zw blend modulate
                fixed blend : TEXCOORD2;
                UNITY_FOG_COORDS(3)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = float4(TRANSFORM_TEX(v.uv, _MainTex), TRANSFORM_TEX(v.uv, _MainTex2));
                o.uv2 = float4(v.uv2, TRANSFORM_TEX(v.uv, _BlendModulate));
                o.blend = v.color.a;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv.xy) * _Color;
                if (_HasBlend > 0.5)
                {
                    fixed4 second = tex2D(_MainTex2, i.uv.zw) * _Color2;
                    half t = i.blend;
                    if (_HasModulate > 0.5)
                    {
                        // Source: smoothstep(g - r, g + r, alpha) gives the painted blend a textured edge.
                        half2 m = tex2D(_BlendModulate, i.uv2.zw).rg;
                        t = smoothstep(m.g - m.r, m.g + m.r, t);
                    }
                    albedo = lerp(albedo, second, saturate(t));
                }
                if (_Mode > 0.5 && _Mode < 1.5) clip(albedo.a - _Cutoff);

                half3 light = tex2D(_Lightmap, i.uv2.xy).rgb * _LightmapScale;
                half3 color = albedo.rgb * light;
                color = lerp(color, albedo.rgb, _SelfIllum * albedo.a);
                fixed4 result = fixed4(color, _Mode > 1.5 ? albedo.a : 1);
                if (_Mode > 2.5) result.rgb *= albedo.a;
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull [_Cull]
            ZWrite On

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            half _Cutoff, _Mode;

            struct v2f
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                if (_Mode > 0.5) clip(tex2D(_MainTex, i.uv).a * _Color.a - (_Mode < 1.5 ? _Cutoff : 0.5));
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback Off
}
