Shader "Source/Skybox6Sided"
{
    Properties
    {
        _FrontTex ("Front (+Z)", 2D) = "grey" {}
        _BackTex ("Back (-Z)", 2D) = "grey" {}
        _LeftTex ("Left (-X)", 2D) = "grey" {}
        _RightTex ("Right (+X)", 2D) = "grey" {}
        _UpTex ("Up (+Y)", 2D) = "grey" {}
        _DownTex ("Down (-Y)", 2D) = "grey" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Exposure ("Exposure", Range(0,8)) = 1
        _Rotation ("Rotation", Range(0,360)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "VRCFallback"="Unlit" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _FrontTex, _BackTex, _LeftTex, _RightTex, _UpTex, _DownTex;
            fixed4 _Tint;
            half _Exposure;
            half _Rotation;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float angle = radians(_Rotation);
                float sineValue, cosineValue;
                sincos(angle, sineValue, cosineValue);
                float3 direction = normalize(i.direction);
                direction.xz = float2(cosineValue * direction.x - sineValue * direction.z,
                                      sineValue * direction.x + cosineValue * direction.z);

                float3 absoluteDirection = abs(direction);
                float2 uv;
                fixed4 color;
                if (absoluteDirection.x >= absoluteDirection.y && absoluteDirection.x >= absoluteDirection.z)
                {
                    if (direction.x >= 0.0)
                    {
                        uv = float2(-direction.z, direction.y) / absoluteDirection.x;
                        color = tex2D(_RightTex, uv * 0.5 + 0.5);
                    }
                    else
                    {
                        uv = float2(direction.z, direction.y) / absoluteDirection.x;
                        color = tex2D(_LeftTex, uv * 0.5 + 0.5);
                    }
                }
                else if (absoluteDirection.y >= absoluteDirection.z)
                {
                    if (direction.y >= 0.0)
                    {
                        uv = float2(direction.x, -direction.z) / absoluteDirection.y;
                        color = tex2D(_UpTex, uv * 0.5 + 0.5);
                    }
                    else
                    {
                        uv = float2(direction.x, direction.z) / absoluteDirection.y;
                        color = tex2D(_DownTex, uv * 0.5 + 0.5);
                    }
                }
                else if (direction.z >= 0.0)
                {
                    uv = float2(direction.x, direction.y) / absoluteDirection.z;
                    color = tex2D(_FrontTex, uv * 0.5 + 0.5);
                }
                else
                {
                    uv = float2(-direction.x, direction.y) / absoluteDirection.z;
                    color = tex2D(_BackTex, uv * 0.5 + 0.5);
                }

                return fixed4(color.rgb * _Tint.rgb * _Exposure, color.a * _Tint.a);
            }
            ENDCG
        }
    }
    FallBack Off
    CustomEditor "SourceVMTUnity2022.Editor.SourceMaterialStudioGUI_SFMStyle"
}
