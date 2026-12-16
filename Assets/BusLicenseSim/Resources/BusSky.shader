// 맑은 날의 옅은 하늘: 지평선의 뿌연 빛, 위로 갈수록 파란색, 얇은 뭉게구름.
Shader "BusSim/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.27,0.48,0.76,1) _Mid ("Mid", Color) = (0.53,0.71,0.88,1) _Horizon ("Horizon", Color) = (0.80,0.87,0.91,1) _Ground ("Ground", Color) = (0.46,0.49,0.46,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            fixed4 _Zenith, _Mid, _Horizon, _Ground; sampler2D _BusNoise;
            struct v2f { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.d = v.vertex.xyz; return o; }
            float N (float2 p) { return tex2Dlod(_BusNoise, float4(p, 0, 0)).r; }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.d); float y = saturate(d.y);
                float3 c = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.30, y)); c = lerp(c, _Zenith.rgb, smoothstep(0.18, 0.95, y));
                float s = saturate(dot(d, _WorldSpaceLightPos0.xyz));
                c += float3(1.0, 0.93, 0.80) * (pow(s, 12.0) * 0.10 + pow(s, 220.0) * 0.35); c = lerp(c, float3(1, 0.99, 0.95), smoothstep(0.9992, 0.9997, s));
                float2 p = d.xz / (y + 0.16) * 0.11 + float2(0.31, 0.12);
                float f = N(p) * 0.52 + N(p * 2.3 + 0.37) * 0.28 + N(p * 5.1 + 0.71) * 0.14 + N(p * 11.0) * 0.06;
                float a = smoothstep(0.50, 0.74, f) * smoothstep(0.02, 0.20, y) * 0.85;
                float sh = smoothstep(0.50, 0.86, f);
                c = lerp(c, lerp(float3(0.97, 0.98, 1.0), float3(0.80, 0.84, 0.90), sh * 0.8) + pow(s, 8.0) * 0.06, a);
                c = lerp(c, _Ground.rgb, smoothstep(0.0, -0.12, d.y));
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
