// 채점기·계기 화면: 스스로 빛나는 화면에 옅은 유리 반사.
Shader "BusSim/Screen"
{
    Properties { _MainTex ("View", 2D) = "black" {} }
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
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * 0.94;
                half sheen = smoothstep(0.30, 0.0, abs(i.uv.x * 0.6 + i.uv.y - 1.25)) * 0.05;
                return fixed4(c.rgb + sheen, 1);
            }
            ENDCG
        }
    }
}
