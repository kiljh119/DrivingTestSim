// 차체 바깥면. 유리 자리(텍스처 알파 0)는 뚫어서 안이 보이게 하고, 유리는 BusGlass 가 따로 그린다.
Shader "BusSim/Body"
{
    Properties { _MainTex ("Paint", 2D) = "white" {} _Smooth ("Smoothness", Range(0,1)) = 0.7 }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Back
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        sampler2D _MainTex; half _Smooth;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            clip(c.a - 0.5);
            o.Albedo = c.rgb; o.Metallic = 0; o.Smoothness = _Smooth; o.Alpha = 1;
        }
        ENDCG
    }
}
