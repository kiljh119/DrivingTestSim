// 나뭇잎: 잎 무늬 텍스처의 빈 곳을 잘라내고(알파 테스트) 양면으로 그린다.
Shader "BusSim/Leaves"
{
    Properties { _MainTex ("Leaves", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _Cutoff ("Cutoff", Range(0,1)) = 0.35 _Glow ("Glow", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert alphatest:_Cutoff addshadow
        sampler2D _MainTex; fixed4 _Color; half _Glow;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = c.rgb * _Color.rgb; o.Alpha = c.a; o.Emission = c.rgb * _Glow;
        }
        ENDCG
    }
}
