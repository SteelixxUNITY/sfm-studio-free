// The "fake skybox" of an imported Source map, drawn on the map's own sky brushes
// (tools/toolsskybox). Like in Source, the sky is only seen from inside the map: from
// outside, those faces are back-facing and culled, so the void around the map stays empty.
// The panorama is baked from the map's 3D skybox (seen from its sky_camera) on top of the
// 2D skybox, so the distant 3D scenery appears around the playable area for one texture fetch.
Shader "Source/BSP Sky"
{
    Properties
    {
        [NoScaleOffset] _SkyTex ("Sky Panorama (baked)", 2D) = "grey" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        [HideInInspector] _ZWrite ("Depth Write", Float) = 1
        // Live 3D skybox: the sky brushes write depth AT THE FAR PLANE. That still hides the camera's skybox
        // (drawn after opaques wherever depth is empty - the black void would paint over the sky), while the
        // scaled-up 3D skybox room, closer than the far plane, draws in front of them.
        [HideInInspector] _FarDepth ("Depth At Far Plane (live 3D skybox)", Float) = 0
        [HideInInspector] _BoundsMin ("Map Bounds Min (w = 1: only inside)", Vector) = (0,0,0,0)
        [HideInInspector] _BoundsMax ("Map Bounds Max", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "VRCFallback"="Hidden" }
        Cull Back
        ZWrite [_ZWrite]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _SkyTex;
            fixed4 _Tint;
            half _Exposure, _Rotation;
            float4 _BoundsMin, _BoundsMax;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 objectPos : TEXCOORD0;
                float3 objectCamera : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.objectPos = v.vertex.xyz;
                // The camera in the sky mesh's own space, so a moved / rotated map keeps its sky aligned.
                o.objectCamera = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                return o;
            }

            // Same lat-long layout as Unity's Skybox/Panoramic (and RenderTexture.ConvertToEquirect).
            float2 RadialCoords(float3 direction)
            {
                float3 n = normalize(direction);
                float latitude = acos(clamp(n.y, -1.0, 1.0));
                float longitude = atan2(n.z, n.x);
                return float2(0.5, 1.0) - float2(longitude, latitude) * float2(0.5 / UNITY_PI, 1.0 / UNITY_PI);
            }

            half _FarDepth;

            fixed4 frag(v2f i, out float depth : SV_Depth) : SV_Target
            {
                // Like Source: the sky only exists while you are inside the map. From outside, the far
                // sky walls would face the camera, so they are dropped and the void shows instead.
                if (_BoundsMin.w > 0.5 && (any(i.objectCamera < _BoundsMin.xyz) || any(i.objectCamera > _BoundsMax.xyz))) discard;
                float3 direction = i.objectPos - i.objectCamera;
                // RenderTexture.ConvertToEquirect puts its forward direction a quarter turn from where the panoramic
                // lookup below expects it: +270 degrees lines the baked sky up with the map's real 2D skybox (measured:
                // per-pixel error 0.06 at 270, ~2.0 at 0, 90 and 180). _Rotation stays a user offset on top.
                float angle = radians(_Rotation + 270.0);
                float s, c;
                sincos(angle, s, c);
                direction.xz = float2(c * direction.x - s * direction.z, s * direction.x + c * direction.z);
                // Level 0 only: the panorama has no mips, and this avoids a seam where longitude wraps.
                half3 color = tex2Dlod(_SkyTex, float4(RadialCoords(direction), 0, 0)).rgb;
                #if defined(UNITY_REVERSED_Z)
                depth = _FarDepth > 0.5 ? 1e-6 : i.pos.z;
                #else
                depth = _FarDepth > 0.5 ? 1.0 - 1e-6 : i.pos.z;
                #endif
                return fixed4(color * _Tint.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceBspShaderGUI"
}
