// Lies on whatever is seen inside of its box: the ground, stairs, slopes. AreaView tells it the shape of the area, in metres.
// It needs the depth of the picture: turn on Depth Texture in the URP asset.
Shader "LazyDude/Area Mark"
{
    Properties
    {
        [HDR] _Color ("Inside", Color) = (1, 0.35, 0.1, 0.18)
        [HDR] _FillColor ("Filled", Color) = (1, 0.35, 0.1, 0.4)
        [HDR] _EdgeColor ("Edge", Color) = (1, 0.5, 0.2, 0.9)
        _Edge ("Edge, metres", Range(0, 1)) = 0.08
        _Rough ("Ragged outline, metres", Range(0, 2)) = 0
        [NoScaleOffset] _Pattern ("Picture", 2D) = "white" {}
        _PatternSize ("Metres of the picture", Range(0.1, 20)) = 3
        _Cracks ("Cracks", Range(0, 1)) = 0
        _CrackSize ("Metres between cracks", Range(0.1, 5)) = 0.8
        _CrackWidth ("Width of the cracks", Range(0.01, 0.5)) = 0.08
        [HideInInspector] _Alpha ("", Float) = 1
    }
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            // Also seen when the camera is inside of the box.
            Cull Front
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            float4 _Color, _FillColor, _EdgeColor;
            float _Edge, _Rough, _PatternSize, _Cracks, _CrackSize, _CrackWidth;
            float4 _Place;   // x and z in the world, sine and cosine of its yaw
            float4 _Shape;   // near, far, half the width of a strip (0: round), half the angle
            float4 _Seen;    // from, to
            float _Filled, _Alpha;

            struct Varyings { float4 position : SV_POSITION; float fog : TEXCOORD0; };

            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex.xyz);
                o.fog = ComputeFogFactor(o.position.z);
                return o;
            }

            float2 Hash(float2 p) { return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i).x, Hash(i + float2(1, 0)).x, f.x), lerp(Hash(i + float2(0, 1)).x, Hash(i + 1).x, f.x), f.y);
            }

            // How far it is to the border between two stones.
            float Crack(float2 p)
            {
                float2 cell = floor(p), inside = frac(p), nearest = 0, way = 0;
                float best = 8;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y), r = o + Hash(cell + o) - inside;
                    float d = dot(r, r);
                    if (d < best) { best = d; way = r; nearest = o; }
                }
                best = 8;
                for (int v = -2; v <= 2; v++) for (int u = -2; u <= 2; u++)
                {
                    float2 o = nearest + float2(u, v), r = o + Hash(cell + o) - inside;
                    if (dot(way - r, way - r) > 0.00001) best = min(best, dot(0.5 * (way + r), normalize(r - way)));
                }
                return best;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.position);
                float depth = SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(screen, depth, UNITY_MATRIX_I_VP);
                float3 box = TransformWorldToObject(world);
                // Only what lies, not walls and legs.
                float3 normal = normalize(cross(ddy(world), ddx(world)));
                clip(0.5 - max(max(abs(box.x), abs(box.y)), abs(box.z)));
                float lies = saturate((abs(normal.y) - 0.35) * 5);

                float2 off = world.xz - _Place.xy;
                float2 at = float2(off.x * _Place.w - off.y * _Place.z, off.x * _Place.z + off.y * _Place.w);   // to the right, ahead
                bool strip = _Shape.z > 0;
                float away = strip ? at.y : length(at);
                // Metres to its outline, above 0 inside.
                float edge = min(away - (_Shape.x > 0 || strip ? _Shape.x : -1000), _Shape.y - away);
                if (strip) edge = min(edge, _Shape.z - abs(at.x));
                else if (_Shape.w < 3.1415) edge = min(edge, away * sin(clamp(_Shape.w - abs(atan2(at.x, at.y)), -1.5707, 1.5707)));
                if (_Rough > 0) edge -= _Rough * Noise(world.xz * 1.7);
                float soft = max(0.005, fwidth(away));
                float inside = saturate(edge / soft + 0.5) * step(_Seen.x, away) * saturate((_Seen.y - away) / soft + 0.5);

                float4 color = lerp(_Color, _FillColor, saturate((_Filled - away) / soft + 0.5));
                color *= SAMPLE_TEXTURE2D_LOD(_Pattern, sampler_Pattern, at / _PatternSize + 0.5, 0);
                if (_Cracks > 0)
                {
                    float gap = Crack(at / _CrackSize) * _CrackSize;
                    // Thinner toward the outside.
                    float wide = _CrackWidth * saturate(1.15 - away / max(_Shape.y, 0.01));
                    color.a *= lerp(1, 1 - smoothstep(wide * 0.5, wide + 0.01, gap), _Cracks);
                }
                if (_Edge > 0) color = lerp(color, _EdgeColor, saturate((_Edge - edge) / soft + 0.5));
                color.a = saturate(color.a) * inside * lies * _Alpha;
                color.rgb = MixFog(color.rgb, i.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
