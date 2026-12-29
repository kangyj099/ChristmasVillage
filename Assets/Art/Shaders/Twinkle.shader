// 트리 옷에 단 전구. 전구마다 사각형 하나이고, 네 꼭짓점이 모두 전구 가운데에 있다. 그릴 때 카메라 쪽을 보게 펼친다.
Shader "Christmas Village/Twinkle"
{
    Properties
    {
        _BaseColor("색", Color) = (1, 1, 1, 1)
        _Size("빛무리 반지름 (미터)", Float) = 0.12
        _GrowFrom("이보다 멀면 멀어진 만큼 크게 그리는 거리 (미터)", Float) = 8
        _Bulb("빛무리에서 알맹이가 차지하는 비율", Range(0, 1)) = 0.27
        _Dim("꺼졌을 때의 밝기", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-1" "RenderType" = "Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Size;
                float _GrowFrom;
                half _Bulb;
                half _Dim;
            CBUFFER_END

            struct Attributes
            {
                float3 center : POSITION;
                half4 color : COLOR;
                float2 corner : TEXCOORD0; // -1에서 1
                float2 rhythm : TEXCOORD1; // 깜빡임이 시작하는 때와 빠르기 (라디안)
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR; // 알파는 켜진 정도
                float2 corner : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 view = TransformWorldToView(TransformObjectToWorld(input.center));
                float size = _Size * max(1, -view.z / _GrowFrom);
                view.xy += input.corner * size;
                output.position = TransformWViewToHClip(view);
                // 빛무리가 옷에 묻히지 않게, 가리는지 따질 때만 카메라 쪽으로 당긴다.
                float4 nearer = TransformWViewToHClip(view + float3(0, 0, size));
                output.position.z = nearer.z / nearer.w * output.position.w;
                output.color = half4(input.color.rgb * _BaseColor.rgb, smoothstep(-0.4, 0.7, sin(_Time.y * input.rhythm.y + input.rhythm.x)));
                output.corner = input.corner;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half away = length(input.corner);
                half lit = input.color.a;
                half bulb = 1 - smoothstep(_Bulb * 0.85, _Bulb, away);
                half halo = saturate(1 - away);
                halo *= halo * lit;
                // 알맹이 가운데만 희게 해서 납작해 보이지 않게 한다.
                half shine = 1 - smoothstep(0, _Bulb, length(input.corner - half2(-0.25, 0.3) * _Bulb));
                half3 core = input.color.rgb * lerp(_Dim, 1, lit) + shine * lerp(0.12, 0.7, lit);
                return half4(core * bulb + input.color.rgb * halo * (1 - bulb), max(bulb, halo * 0.5));
            }
            ENDHLSL
        }
    }
}
