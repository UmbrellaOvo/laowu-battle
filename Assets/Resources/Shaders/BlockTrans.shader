Shader "LaoWu/BlockTrans"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Tint;
            float _LaoWuNight;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = UnityObjectToWorldNormal(v.normal);
                float3 L = normalize(float3(0.45, 0.82, -0.38));
                float ndl = dot(n, L);
                float shade = 0.72 + 0.34 * saturate(ndl);
                fixed4 c = v.color * _Tint;
                fixed3 col = c.rgb * shade;
                if (_LaoWuNight > 0.001)
                {
                    float lum = dot(col, fixed3(0.30, 0.59, 0.11));
                    fixed3 nv = fixed3(lum * 0.42 + 0.015, lum * 1.55 + 0.075, lum * 1.25 + 0.055);
                    col = lerp(col, nv, saturate(_LaoWuNight));
                }
                o.color = fixed4(col, c.a);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return i.color;
            }
            ENDCG
        }
    }
}
