Shader "Hidden/PaintBake"
{
    Properties { _MainTex ("그림자", 2D) = "white" {} }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        ENDCG

        Pass // 붓 자국: 물체의 겉면을 구운 그림의 자리에 펼쳐 놓고, 그 자리의 실제 위치에 붓을 찍는다.
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.0
            float4 _Place; // 이 물체가 구운 그림에서 차지하는 자리
            struct Point { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };

            Point Vert(float4 vertex : POSITION, float3 normal : NORMAL, float2 bakeUV : TEXCOORD1)
            {
                Point o;
                float2 at = (bakeUV * _Place.xy + _Place.zw) * 2 - 1;
                #if UNITY_UV_STARTS_AT_TOP
                at.y = -at.y;
                #endif
                o.clip = float4(at, 0.5, 1);
                o.world = mul(unity_ObjectToWorld, vertex).xyz;
                o.normal = UnityObjectToWorldNormal(normal);
                return o;
            }

            float3 Random(float3 p)
            {
                p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453);
            }

            /// 길쭉한 붓 자국을 겹쳐 찍는다. 자국마다 -1에서 1 사이의 진하기를 하나씩 갖고, 나중에 찍은 것이 앞의 것을 덮는다.
            float Strokes(float3 world, float3 normal, float size)
            {
                float3 cell = floor(world / size);
                float2 sum = 0.0001;
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                {
                    float3 home = cell + float3(x, y, z), random = Random(home), more = Random(home + 31.7);
                    float3 away = (world - (home + random) * size) / size;
                    float3 side = normalize(cross(normal, float3(0.35, 1, 0.2))), up = cross(side, normal);
                    float angle = (more.x - 0.5) * 2.2 + 0.7;
                    float3 along = side * cos(angle) + up * sin(angle), across = cross(normal, along);
                    float2 spot = float2(dot(away, along) / 1.05, dot(away, across) / 0.42);
                    float far = dot(spot, spot) + pow(dot(away, normal) / 0.9, 2);
                    float weight = smoothstep(1, 0.72, far) * exp(9 * more.y);
                    float bristle = sin(spot.y * 11 + random.x * 40) * 0.22;
                    sum += float2(more.z * 2 - 1 + bristle, 1) * weight;
                }
                return sum.x / sum.y;
            }

            float4 Frag(Point i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float near = Strokes(i.world, normal, 1.1) * 0.6 + Strokes(i.world + 7.3, normal, 0.5) * 0.4;
                // 마을 밖의 먼 눈밭은 큰 붓으로 칠한다. 작은 자국은 멀리서 자글자글해 보인다.
                return float4(lerp(near, Strokes(i.world, normal, 4) * 0.7, smoothstep(13, 24, length(i.world.xz))), 0, 0, 1);
            }
            ENDCG
        }
        Pass // 그림자는 그대로 두고 빈 칸에 붓 자국과 트인 정도를 넣는다.
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #pragma target 4.0
            sampler2D _MainTex, _Strokes, _Light;
            float4 _MainTex_TexelSize;
            float _Open; // 하늘이 다 트인 곳의 밝기

            float4 Frag(v2f_img i) : SV_Target
            {
                // 펼친 조각의 가장자리 밖은 가까운 조각의 값으로 채워, 이음매에 빈 줄이 비치지 않게 한다.
                float4 stroke = tex2D(_Strokes, i.uv);
                for (int far = 1; far <= 4 && stroke.a < 0.5; far++)
                    for (int side = 0; side < 8 && stroke.a < 0.5; side++)
                        stroke = tex2D(_Strokes, i.uv + round(float2(cos(side * 0.785398), sin(side * 0.785398))) * far * _MainTex_TexelSize.xy);
                float open = saturate(dot(tex2D(_Light, i.uv).rgb, float3(0.2126, 0.7152, 0.0722)) / _Open);
                open = pow(open, 1.6);
                return float4(tex2D(_MainTex, i.uv).r, stroke.r * 0.5 + 0.5, open, 1);
            }
            ENDCG
        }
    }
}
