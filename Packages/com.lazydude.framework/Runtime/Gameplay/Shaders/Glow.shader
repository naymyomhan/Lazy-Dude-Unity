// Light in the air: the wave of an area, the trail of a weapon. V is 1 where it is brightest, at the tip.
Shader "LazyDude/Glow"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Picture", 2D) = "white" {}
        _Falls ("Falls off from the tip", Range(0, 6)) = 1.5
        _Ends ("Fades at both ends", Range(0, 0.5)) = 0
        [Enum(Glow, 1, Cover, 10)] _Dst ("Blend", Float) = 1
        [HideInInspector] _Alpha ("", Float) = 1
    }
    SubShader
    {
        PackageRequirements { "com.unity.render-pipelines.universal" }
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha [_Dst]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _Color, _MainTex_ST;
            float _Falls, _Ends, _Alpha;

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.position = TransformObjectToHClip(i.position.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float4 color = _Color * i.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv * _MainTex_ST.xy + _MainTex_ST.zw);
                color.a *= pow(saturate(i.uv.y), _Falls);
                if (_Ends > 0) color.a *= smoothstep(0, _Ends, min(i.uv.x, 1 - i.uv.x));
                color.a = saturate(color.a * _Alpha);
                return color;
            }
            ENDHLSL
        }
    }
}
