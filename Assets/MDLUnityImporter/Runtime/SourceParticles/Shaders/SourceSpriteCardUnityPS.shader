// SpriteCard color/blend logic for Unity's own ParticleSystem (used by "Convert to Unity Particle System").
// Vertex streams: Position, Color, UV, UV2, AnimBlend (flipbook frame blending, like $blendframes).
Shader "Source/SpriteCard (Unity Particle System)"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("$basetexture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OverbrightFactor ("$overbrightfactor", Float) = 1
        _AddSelf ("$addself", Float) = 0
        [Toggle] _ExtractGreenAlpha ("$extractgreenalpha", Float) = 0
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        [Toggle] _Mod2x ("$mod2x", Float) = 0
        [Toggle] _AllowHDR ("Allow HDR (off = clamp like Source)", Float) = 0
        [Toggle] _NoFog ("$nofog", Float) = 0
        [Toggle(_DEPTHBLEND)] _DepthBlend ("$depthblend", Float) = 0
        _DepthBlendScale ("$depthblendscale (Source units)", Float) = 50
        _SourceUnitScale ("Unity meters per Source unit", Float) = 0.01
        [HideInInspector] _BlendMode ("Blend Mode", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(Off,0,On,1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma shader_feature_local _DEPTHBLEND
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            fixed4 _Color;
            float _AllowHDR;
            float _OverbrightFactor, _AddSelf, _ExtractGreenAlpha, _BlendFrames, _Mod2x, _NoFog, _DepthBlendScale, _SourceUnitScale, _BlendMode, _SrcBlend;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;      // xy = frame, zw = next frame
                float blend : TEXCOORD1;    // AnimBlend
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float blend : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                half4 c = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = GammaToLinearSpace(c.rgb);
                #endif
                o.color = c;
                o.uv = v.uv;
                o.blend = v.blend;
                o.screenPos = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screenPos.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float4 base = tex2D(_MainTex, i.uv.xy);
                if (_BlendFrames > 0.5) base = lerp(base, tex2D(_MainTex, i.uv.zw), i.blend);
                if (_ExtractGreenAlpha > 0.5) base = float4(base.ggg, base.a);
                half4 color = base * i.color * _Color;
                if (_AddSelf > 0.0)
                {
                    half3 straight = color.rgb;
                    color.rgb = straight * color.a + _AddSelf * straight * i.color.a;
                }
                #ifdef UNITY_COLORSPACE_GAMMA
                color.rgb *= _OverbrightFactor;
                #else
                color.rgb *= pow(max(_OverbrightFactor, 0.0), 2.2);
                #endif
                #ifdef _DEPTHBLEND
                float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos)));
                float fade = saturate((sceneDepth - i.screenPos.z) / max(1e-5, _DepthBlendScale * max(_SourceUnitScale, 1e-6)));
                color.a *= fade;
                if (_SrcBlend < 1.5) color.rgb *= fade;
                #endif
                if (_Mod2x > 0.5)
                {
                    half3 g = color.rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    g = LinearToGammaSpace(g);
                    #endif
                    half3 m = lerp(half3(0.5, 0.5, 0.5), saturate(g), saturate(color.a));
                    #ifndef UNITY_COLORSPACE_GAMMA
                    m = 0.5 * pow(max(2.0 * m, 0.0), 2.2);
                    #endif
                    return half4(m, 1.0);
                }
                if (_AllowHDR < 0.5) color = saturate(color);   // Source renders particles in LDR
                if (_NoFog < 0.5)
                {
                    if (_BlendMode > 0.5 && _BlendMode < 3.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0, 0, 0, 0)); }
                    else { UNITY_APPLY_FOG(i.fogCoord, color); }
                }
                return color;
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "MdlUnityImporter.SourceSpriteCardShaderGUI"
}
