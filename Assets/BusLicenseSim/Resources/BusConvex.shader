// 둥근 볼록거울: 넓은 화각의 카메라 화면을 좌우로 뒤집고, 가장자리로 갈수록 눌러 볼록한 면처럼 보이게 한다.
Shader "BusSim/Convex"
{
    Properties { _MainTex ("View", 2D) = "gray" {} _Half ("Half angle", Float) = 0.9 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Blend SrcAlpha OneMinusSrcAlpha Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Half;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv * 2 - 1; float r = length(p), k = tan(min(r, 1) * _Half) / (tan(_Half) * max(r, 1e-3));
                float2 q = p * k; fixed3 c = tex2D(_MainTex, float2(1 - (q.x * 0.5 + 0.5), q.y * 0.5 + 0.5)).rgb * 0.95;
                c = lerp(c, fixed3(0.03, 0.03, 0.035), smoothstep(0.92, 0.95, r));
                return fixed4(c, smoothstep(1.0, 0.98, r));
            }
            ENDCG
        }
    }
}
