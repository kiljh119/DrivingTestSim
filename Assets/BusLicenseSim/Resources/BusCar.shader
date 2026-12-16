// 배경 자동차. 텍스처 알파 0 = 차체 색, 0.5 = 무광 부품, 1 = 유리·등.
Shader "BusSim/Car"
{
    Properties { _MainTex ("Parts", 2D) = "white" {} _Color ("Paint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex); half body = 1 - smoothstep(0.1, 0.4, c.a), gl = smoothstep(0.6, 0.9, c.a);
            o.Albedo = lerp(c.rgb, c.rgb * _Color.rgb, body); o.Smoothness = body * 0.78 + gl * 0.92 + 0.12 * (1 - body) * (1 - gl); o.Metallic = body * 0.15; o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
