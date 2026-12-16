// 차 유리. 바깥에서 볼 때만 그린다(하늘이 비치고 안이 어둡게 보인다). 운전석에서는 맑게 보인다.
Shader "BusSim/Glass"
{
    Properties { _MainTex ("Paint", 2D) = "white" {} _Tint ("Tint", Color) = (0.03,0.045,0.05,0.5) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-30" "IgnoreProjector"="True" }
        Cull Back
        CGPROGRAM
        #pragma surface surf Standard alpha:premul noshadow
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Tint;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            clip(0.5 - tex2D(_MainTex, IN.uv_MainTex).a);
            o.Albedo = _Tint.rgb; o.Metallic = 0; o.Smoothness = 0.96; o.Alpha = _Tint.a;
        }
        ENDCG
    }
}
