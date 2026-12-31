// Source Filmmaker's camera bloom: quarter-size copy of the frame, gaussian blur, added back times bloomScale.
Shader "Hidden/SFM/Camera Look"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _SfmBloomTex;
    sampler2D_half _CameraMotionVectorsTexture;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    float4 _SfmLens; // x blur radius (px) at infinity, y focus distance, z largest radius (px), w shutter / frame time
    float4 _MainTex_TexelSize, _SfmBlurStep, _SfmLook; // _SfmLook: bloom scale, bloom width, tone map scale

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    // NaN / negative safe, and SFM's frame buffer does not keep endless highlights either.
    float3 Clean(float3 c) { return min(max(c, 0.0), 16.0); }

    float4 Downsample(v2f i) : SV_Target
    {
        float2 t = _MainTex_TexelSize.xy;
        float3 c = Clean(tex2D(_MainTex, i.uv + t * float2(-1, -1)).rgb) + Clean(tex2D(_MainTex, i.uv + t * float2(1, -1)).rgb)
                 + Clean(tex2D(_MainTex, i.uv + t * float2(-1, 1)).rgb) + Clean(tex2D(_MainTex, i.uv + t * float2(1, 1)).rgb);
        return float4(c * 0.25, 1);
    }

    float4 Blur(v2f i) : SV_Target
    {
        float sigma = max(_SfmLook.y, 0.5) * 0.39; // matched to SFM's viewport
        float3 sum = 0; float total = 0;
        [loop] for (int k = -17; k <= 17; k++)
        {
            float w = exp(-0.5 * k * k / (sigma * sigma));
            sum += tex2Dlod(_MainTex, float4(i.uv + _SfmBlurStep.xy * k, 0, 0)).rgb * w;
            total += w;
        }
        return float4(sum / total, 1);
    }

    float4 Combine(v2f i) : SV_Target
    {
        float4 scene = tex2D(_MainTex, i.uv);
        scene.rgb = (max(scene.rgb, 0.0) + tex2D(_SfmBloomTex, i.uv).rgb * _SfmLook.x) * _SfmLook.z;
        // Dark fog and glow only span a few of the screen's 256 steps: half a step of fine noise hides the bands.
        float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))) - 0.5;
        #if !defined(UNITY_COLORSPACE_GAMMA)
        // (the exact conversions: Unity's quick ones turn very dark tones black)
        float3 c = scene.rgb, g;
        g = float3(LinearToGammaSpaceExact(c.r), LinearToGammaSpaceExact(c.g), LinearToGammaSpaceExact(c.b)) + noise / 255.0;
        g = max(g, 0.0);
        g = float3(GammaToLinearSpaceExact(g.r), GammaToLinearSpaceExact(g.g), GammaToLinearSpaceExact(g.b));
        scene.rgb = c > 0.0 && c < 0.9 ? g : c;
        #endif
        return scene;
    }
    float EyeDepth(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }
    float Circle(float depth) { return min(_SfmLens.x * abs(depth - _SfmLens.y) / max(depth, 1e-3), _SfmLens.z); }

    // Depth of field: thin lens, like SFM moving the camera around its aperture while it stays aimed at the focus point.
    float4 Focus(v2f i) : SV_Target
    {
        float centerDepth = EyeDepth(i.uv), centerCircle = Circle(centerDepth);
        float4 scene = tex2Dlod(_MainTex, float4(i.uv, 0, 0));
        float3 sum = Clean(scene.rgb); float total = 1;
        float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))) * 6.2831853;
        [loop] for (int k = 0; k < 64; k++)
        {
            float r = sqrt((k + 0.5) / 64.0) * _SfmLens.z;
            float s, c; sincos(k * 2.39996323 + noise, s, c);
            float2 uv = i.uv + float2(c, s) * r * _MainTex_TexelSize.xy;
            float depth = EyeDepth(uv), circle = Circle(depth);
            if (depth > centerDepth) circle = min(circle, centerCircle * 1.5); // a blurry background must not leak over sharp things
            float w = saturate(circle - r + 1.0);
            sum += Clean(tex2Dlod(_MainTex, float4(uv, 0, 0)).rgb) * w;
            total += w;
        }
        return float4(sum / total, scene.a);
    }

    // Motion blur: smear along how far each pixel moved while the shutter was open.
    float4 Motion(v2f i) : SV_Target
    {
        float2 move = tex2D(_CameraMotionVectorsTexture, i.uv).xy * _SfmLens.w;
        float len = length(move);
        if (len > 0.06) move *= 0.06 / len;
        float4 scene = tex2Dlod(_MainTex, float4(i.uv, 0, 0));
        float3 sum = 0;
        float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
        [loop] for (int k = 0; k < 16; k++) sum += Clean(tex2Dlod(_MainTex, float4(i.uv + move * ((k + noise) / 16.0 - 0.5), 0, 0)).rgb);
        return float4(sum / 16.0, scene.a);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment Downsample
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment Blur
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment Combine
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment Focus
            #pragma target 3.0
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment Motion
            #pragma target 3.0
            ENDCG }
    }
}
