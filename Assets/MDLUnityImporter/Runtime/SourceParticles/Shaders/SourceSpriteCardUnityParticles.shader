// Source SpriteCard for Unity's own ParticleSystem (made by "Convert to Unity Particle System").
// Same color/blend math as Source/SpriteCard, and the Source sprite sheet is sampled exactly like the
// PCF runtime (CSheet: 512 samples per sequence, frame blending) from a baked lookup texture.
//
// Particle System > Renderer > Custom Vertex Streams (set by the converter, in this order):
//   Position, Color, UV, Custom1.xyz (sequence, animation rate, rate mode), AgePercent, InvStartLifetime, Size.x
Shader "Source/SpriteCard (Unity Particles)"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("$basetexture", 2D) = "white" {}
        [NoScaleOffset] _BaseTexture2 ("$basetexture2", 2D) = "black" {}
        [NoScaleOffset] _RampTexture ("$ramptexture", 2D) = "white" {}
        [Toggle] _UseRamp ("Use $ramptexture", Float) = 0
        [Enum(Normal,0,Rotate 90,1,Rotate 180,2,Rotate 270,3)] _TextureRotation ("Texture Orientation", Float) = 0
        _Color ("Tint (Unity extra)", Color) = (1,1,1,1)
        _OverbrightFactor ("$overbrightfactor", Float) = 1
        _AddSelf ("$addself", Float) = 0
        _AddBaseTexture2 ("$addbasetexture2", Float) = 0
        [Toggle] _ExtractGreenAlpha ("$extractgreenalpha", Float) = 0
        [Toggle] _Mod2x ("$mod2x", Float) = 0
        [Toggle] _AllowHDR ("Allow HDR (off = clamp like Source)", Float) = 0
        [Toggle] _BlendFrames ("$blendframes", Float) = 1
        [Toggle] _MaxLumFrameBlend1 ("$maxlumframeblend1", Float) = 0
        [Toggle(_DEPTHBLEND)] _DepthBlend ("$depthblend", Float) = 0
        _DepthBlendScale ("$depthblendscale (Source units)", Float) = 50
        [Toggle] _InverseDepthBlend ("$inversedepthblend", Float) = 0
        _StartFadeSize ("$startfadesize", Float) = 10
        _EndFadeSize ("$endfadesize", Float) = 20
        _MaxDistance ("$maxdistance (Source units)", Float) = 100000
        _FarFadeInterval ("$farfadeinterval (Source units)", Float) = 400
        [Toggle] _NoFog ("$nofog", Float) = 0
        [Enum(Translucent,0,Additive,1,AddOverBlend,2,Premultiplied,3,Mod2x,4,Opaque,5)] _BlendMode ("Source Blend Mode", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(Off,0,On,1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test ($ignorez = Always)", Float) = 4
        [HideInInspector] _SourceUnitScale ("Unity meters per Source unit", Float) = 0.01
        [NoScaleOffset] _SheetLUT ("Sprite sheet table (baked)", 2D) = "black" {}
        _SheetRows ("Sprite sheet sequences (0 = no sheet)", Float) = 0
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
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma shader_feature_local _DEPTHBLEND
            #include "UnityCG.cginc"
            #include "SourceUnityParticleSheet.cginc"

            sampler2D _MainTex, _BaseTexture2, _RampTexture;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            fixed4 _Color;
            float _UseRamp, _OverbrightFactor, _AddSelf, _AddBaseTexture2, _ExtractGreenAlpha, _Mod2x, _BlendFrames, _MaxLumFrameBlend1;
            float _DepthBlendScale, _InverseDepthBlend, _StartFadeSize, _EndFadeSize, _MaxDistance, _FarFadeInterval, _NoFog;
            float _BlendMode, _SrcBlend, _SourceUnitScale, _AllowHDR;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 t0 : TEXCOORD0;   // uv.xy, custom1.xy
                float4 t1 : TEXCOORD1;   // custom1.z, agePercent, invStartLifetime, size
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
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityWorldToClipPos(world);
                float blend;
                o.uv = SourceSheetUV(v.t0.xy, v.t0.z, v.t0.w, v.t1.x, v.t1.y, v.t1.z, blend);
                o.blend = blend;

                float alphaScale = 1.0;
                float depth = max(1e-4, -mul(UNITY_MATRIX_V, float4(world, 1.0)).z);
                float sizeFactor = v.t1.w * 0.5 / depth;
                if (_EndFadeSize > _StartFadeSize)
                    alphaScale *= saturate((_EndFadeSize - sizeFactor) / (_EndFadeSize - _StartFadeSize));
                if (_FarFadeInterval > 0.0)
                {
                    float distanceSource = distance(world, _WorldSpaceCameraPos) / max(_SourceUnitScale, 1e-6);
                    alphaScale *= saturate((_MaxDistance - distanceSource) / _FarFadeInterval);
                }

                half4 color = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                color.rgb = GammaToLinearSpace(color.rgb);
                #endif
                color.a *= alphaScale;
                o.color = color;
                o.screenPos = ComputeScreenPos(o.pos);
                o.screenPos.z = depth;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float Luminance601(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

            half4 frag(v2f i) : SV_Target
            {
                float4 t0 = tex2D(_MainTex, i.uv.xy);
                float4 t1 = tex2D(_MainTex, i.uv.zw);
                float b = _BlendFrames > 0.5 ? i.blend : 0.0;
                float4 base = lerp(t0, t1, b);
                if (_MaxLumFrameBlend1 > 0.5) base = Luminance601(t0.rgb * (1.0 - b)) > Luminance601(t1.rgb * b) ? t0 : t1;
                if (_ExtractGreenAlpha > 0.5) base = float4(base.ggg, base.a);
                if (_UseRamp > 0.5)
                {
                    float index = base.r;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    index = LinearToGammaSpaceExact(index);
                    #endif
                    base.rgb = tex2D(_RampTexture, float2(saturate(index), 0.5)).rgb;
                }

                half4 color = base * i.color * _Color;
                bool premultiplied = _SrcBlend < 1.5;
                if (_AddBaseTexture2 > 0.0)
                {
                    color.rgb *= color.a;
                    color.rgb += _AddBaseTexture2 * i.color.a * tex2D(_BaseTexture2, i.uv.xy).rgb;
                }
                else if (_AddSelf > 0.0)
                {
                    // Source: premultiply, then add the (premultiplied) color again scaled by $addself and vertex alpha,
                    // so fully transparent texels never glow.
                    color.rgb *= color.a;
                    color.rgb += _AddSelf * i.color.a * color.rgb;
                }

                #ifdef UNITY_COLORSPACE_GAMMA
                color.rgb *= _OverbrightFactor;
                #else
                color.rgb *= pow(max(_OverbrightFactor, 0.0), 2.2);
                #endif

                #ifdef _DEPTHBLEND
                float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos)));
                float fade = saturate((sceneDepth - i.screenPos.z) / max(1e-5, _DepthBlendScale * max(_SourceUnitScale, 1e-6)));
                if (_InverseDepthBlend > 0.5) fade = 1.0 - fade;
                color.a *= fade;
                if (premultiplied) color.rgb *= fade;
                #endif

                if (_Mod2x > 0.5)
                {
                    half3 gammaColor = color.rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                    gammaColor = LinearToGammaSpace(gammaColor);
                    #endif
                    half3 modulate = lerp(half3(0.5, 0.5, 0.5), saturate(gammaColor), saturate(color.a));   // Source clamps to LDR: mod2x can at most double the scene
                    #ifndef UNITY_COLORSPACE_GAMMA
                    modulate = 0.5 * pow(max(2.0 * modulate, 0.0), 2.2);
                    #endif
                    color = half4(modulate, 1.0);
                    if (_NoFog < 0.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0.5, 0.5, 0.5, 0.5)); }
                    return color;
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
