// 사이드미러: 뒤를 보는 카메라 화면을 좌우로 뒤집어 거울처럼 보여준다.
Shader "BusSim/Mirror"
{
    Properties { _MainTex ("View", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = float2(1 - v.texcoord.x, v.texcoord.y); return o; }
            fixed4 frag (v2f i) : SV_Target { return tex2D(_MainTex, i.uv) * 0.95; }
            ENDCG
        }
    }
}
