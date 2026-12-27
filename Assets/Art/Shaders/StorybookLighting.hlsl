#ifndef STORYBOOK_LIGHTING_INCLUDED
#define STORYBOOK_LIGHTING_INCLUDED

// Storybook 셰이더 그래프의 Custom Function 노드가 부르는 함수들.

/// 0에서 1 사이의 밝기를 그늘, 중간, 밝은 곳의 세 단계로 부드럽게 나눈다.
void PaintSteps_float(float Brightness, float2 Edges, float Softness, out float Out)
{
    float2 steps = smoothstep(Edges - Softness, Edges + Softness, Brightness);
    Out = (steps.x + steps.y) * 0.5;
}

#ifdef _SIGHT_FADE
float _SightFade; // SightClearer가 정한다. 0이면 다 보이고 1이면 안 보인다.
#endif

/// 해나 달처럼 멀리서 비추는 빛. Shadow는 그림자 안에서 0이다.
void StorybookMainLight_float(float3 WorldPosition, out float3 Direction, out float3 Color, out float Shadow)
{
#ifdef SHADERGRAPH_PREVIEW
    Direction = normalize(float3(0.5, 0.7, 0.5));
    Color = 1;
    Shadow = 1;
#else
#ifdef _SIGHT_FADE
    // 점을 고르게 흩어 빼면서 옅어진다.
    float2 pixel = ComputeNormalizedDeviceCoordinates(WorldPosition, UNITY_MATRIX_VP) * _ScaledScreenParams.xy;
    clip(InterleavedGradientNoise(floor(pixel), 0) - _SightFade);
#endif
    Light light = GetMainLight(TransformWorldToShadowCoord(WorldPosition), WorldPosition, half4(1, 1, 1, 1));
    Direction = light.direction;
    Color = light.color;
    Shadow = light.shadowAttenuation;
#endif
}

/// 가로등과 성냥불처럼 가까운 빛. 해와 같은 단계로 나눈다.
void StorybookLamps_float(float3 WorldPosition, float3 Normal, float2 ScreenUV, float Brush, float2 Edges, float Softness, out float3 Color)
{
    Color = 0;
#ifndef SHADERGRAPH_PREVIEW
    InputData inputData = (InputData)0; // 아래 반복문이 이 이름의 변수를 읽는다.
    inputData.positionWS = WorldPosition;
    inputData.normalizedScreenSpaceUV = ScreenUV;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light light = GetAdditionalLight(lightIndex, WorldPosition, half4(1, 1, 1, 1));
        float strongest = max(max(light.color.r, light.color.g), max(light.color.b, 0.0001));
        float power = strongest * light.distanceAttenuation * light.shadowAttenuation * (dot(Normal, light.direction) * 0.5 + 0.5);
        // 빛 바로 옆이 하얗게 타지 않도록 세기를 0에서 1 사이로 줄인다.
        float brightness = power / (1 + power);
        float painted;
        PaintSteps_float(brightness + Brush * saturate(brightness * 4), Edges, Softness, painted);
        Color += light.color / strongest * lerp(brightness, painted, 0.6);
    LIGHT_LOOP_END
#endif
}
#endif
