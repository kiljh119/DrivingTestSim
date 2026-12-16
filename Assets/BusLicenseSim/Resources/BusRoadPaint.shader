// 노면 표시: 아스팔트 위에 얇게 덮은 도료. 바퀴가 지나는 곳과 군데군데가 벗겨지고 가장자리가 거칠다.
Shader "BusSim/RoadPaint"
{
    Properties { _Color ("Paint", Color) = (1,1,1,1) _Wear ("Wear", Range(0,1)) = 0.6 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "ForceNoShadowCasting"="True" }
        Offset -1, -1
        CGPROGRAM
        #pragma surface surf Standard decal:blend
        #pragma target 3.0
        sampler2D _BusNoise, _BusWear; float4 _BusWearRect; fixed4 _Color; half _Wear;
        struct Input { float3 worldPos; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 p = IN.worldPos.xz; float2 r = float2(p.x * 0.6 - p.y * 0.8, p.x * 0.8 + p.y * 0.6);
            fixed4 a = tex2D(_BusNoise, p / 21.0), b = tex2D(_BusNoise, r / 2.3);
            half t = tex2D(_BusWear, (p - _BusWearRect.xy) * _BusWearRect.zw).r;
            half v = b.a * 0.55 + b.r * 0.25 + a.g * 0.5 + t * 0.16;       // 벗겨진 정도
            half chip = smoothstep(0.74, 0.98, v) * _Wear, crack = tex2D(_BusNoise, p / 3.1).b * smoothstep(0.40, 0.60, a.g) * _Wear * 0.7;
            o.Albedo = _Color.rgb * (0.88 + a.r * 0.16 - t * 0.10 + (b.a - 0.5) * 0.08);
            o.Smoothness = 0.16; o.Alpha = saturate(0.96 - chip * 0.75 - crack);
        }
        ENDCG
    }
}
