// 땅 재질: 월드 좌표로 무늬를 깔고, 큰 얼룩·땜질·금·바퀴 자국·가장자리 흙먼지를 더해 반복이 눈에 띄지 않게 한다.
Shader "BusSim/Ground"
{
    Properties
    {
        _MainTex ("Surface", 2D) = "gray" {}
        _Size ("Tile (m)", Float) = 12
        _Macro ("Macro variation", Float) = 0.3
        _Road ("Road wear", Range(0,1)) = 0
        _Patch ("Repairs", Range(0,1)) = 0
        _Smooth ("Smoothness", Range(0,1)) = 0.08
        _Mix ("Rotated mix", Range(0,1)) = 0.38
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex, _BusNoise, _BusWear; float4 _BusWearRect; float _Size; half _Macro, _Road, _Patch, _Smooth, _Mix; fixed4 _Tint;
        struct Input { float3 worldPos; float3 worldNormal; };
        float hash (float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 w = IN.worldPos; float up = step(0.5, abs(IN.worldNormal.y));
            float2 p = lerp(float2(w.x + w.z, w.y), w.xz, up), r = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
            fixed3 c = tex2D(_MainTex, p / _Size).rgb * (1 - _Mix) + tex2D(_MainTex, r / (_Size * 0.618)).rgb * _Mix;
            fixed4 n = tex2D(_BusNoise, p / 43.0), n2 = tex2D(_BusNoise, r / 19.0);
            half m = n.r * 0.6 + n2.g * 0.4 - 0.5;
            c *= (1 + m * _Macro * 2) * _Tint.rgb;
            half s = _Smooth;
            if (_Patch > 0 && up > 0.5)
            {
                float2 cell = float2(15, 9), q = p / cell, id = floor(q), f = (frac(q) - 0.5) * cell;
                float h = hash(id); float2 hs = float2(1.2 + h * 2.6, 0.7 + frac(h * 7.0) * 1.3), off = (float2(frac(h * 13.0), frac(h * 29.0)) - 0.5) * 3;
                float2 d = abs(f - off) - hs; float e = max(d.x, d.y) + (n2.r - 0.5) * 0.08;
                float on = step(0.80, frac(h * 57.0)) * _Patch;
                c *= 1 - on * (smoothstep(0.02, -0.02, e) * 0.20 + smoothstep(0.05, 0.01, abs(e)) * 0.28); // 땜질한 자리와 이음매
                float crack = tex2D(_BusNoise, p / 9.0).b * smoothstep(0.52, 0.68, n2.r * 0.5 + n.g * 0.5);
                c *= 1 - crack * 0.50 * _Patch;
            }
            if (_Road > 0 && up > 0.5)
            {
                fixed4 k = tex2D(_BusWear, (w.xz - _BusWearRect.xy) * _BusWearRect.zw);
                half t = k.r * (0.65 + n2.g * 0.6);
                c *= 1 - t * 0.17 * _Road; s += t * 0.10 * _Road;
                c = lerp(c, c * fixed3(1.10, 1.02, 0.88) + fixed3(0.025, 0.02, 0.01), saturate(k.g * (0.4 + n2.r * 0.8)) * _Road * 0.8);
            }
            o.Albedo = c; o.Smoothness = s; o.Metallic = 0; o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
