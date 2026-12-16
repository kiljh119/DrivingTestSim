// 차체 안쪽면. 바깥면과 같은 모양을 조금 안으로 밀어 그려 문·기둥·천장이 이어진 실내가 되게 한다.
Shader "BusSim/BodyInner"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _Low ("Door trim", Color) = (0.2,0.2,0.2,1) _High ("Pillar", Color) = (0.6,0.6,0.6,1)
        _Belt ("Belt line", Float) = 1 _Inset ("Inset", Float) = 0.03
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Front
        CGPROGRAM
        #pragma surface surf Standard vertex:vert addshadow
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Low, _High; float _Belt, _Inset;
        struct Input { float2 uv_MainTex; float h; };
        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.h = v.vertex.y;
            v.vertex.xyz -= v.normal * _Inset;
            v.normal = -v.normal;
        }
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            clip(c.a - 0.5);
            half up = smoothstep(_Belt - 0.012, _Belt + 0.012, IN.h);
            half3 col = lerp(_Low.rgb, _High.rgb, up);
            // 유리 둘레의 검은 고무·도자기 테두리는 안에서도 검다
            half lum = dot(c.rgb, half3(0.3, 0.59, 0.11));
            col = lerp(half3(0.03, 0.03, 0.033), col, max(1 - up, smoothstep(0.07, 0.12, lum)));
            o.Albedo = col; o.Metallic = 0; o.Smoothness = 0.12; o.Alpha = 1;
        }
        ENDCG
    }
}
