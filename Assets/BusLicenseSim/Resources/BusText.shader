// 3D 글자용: 기본 글꼴 셰이더는 물체를 뚫고 보이므로 깊이 검사를 켠 버전을 쓴다.
Shader "BusSim/Text"
{
    Properties { _MainTex ("Font", 2D) = "white" {} _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Back ZWrite Off ZTest LEqual Offset -1, -1
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Color;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 c : COLOR; };
            v2f vert (appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.c = v.color * _Color; return o; }
            fixed4 frag (v2f i) : SV_Target { fixed4 c = i.c; c.a *= tex2D(_MainTex, i.uv).a; return c; }
            ENDCG
        }
    }
}