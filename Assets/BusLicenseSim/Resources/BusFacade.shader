// 건물 외벽. 텍스처 알파 = 매끄러움: 유리는 하늘이 비친다.
Shader "BusSim/Facade"
{
    Properties { _MainTex ("Wall", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex); half g = smoothstep(0.6, 0.9, c.a);
            o.Albedo = c.rgb; o.Metallic = g * 0.35; o.Smoothness = c.a * 0.94; o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
