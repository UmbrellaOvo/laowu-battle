Shader "LaoWu/ScreenDark"
{
    // Screen-space darkness with a circular lit area centred on the player's cat.
    // _CatUV = cat position in viewport UV; _Radius = lit radius in screen-height units.
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Dark Color", Color) = (0.01, 0.02, 0.06, 0.9)
        _CatUV ("Cat UV", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius", Float) = 0.42
        _Soft ("Soft", Float) = 0.38
        _Aspect ("Aspect", Float) = 1.777
        _InnerTint ("Inner Tint", Float) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _CatUV;
            float _Radius;
            float _Soft;
            float _Aspect;
            float _InnerTint;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 d = i.uv - _CatUV.xy;
                d.x *= _Aspect;
                float dist = length(d);
                float inner = _Radius * (1.0 - _Soft);
                float t = saturate((dist - inner) / max(0.0001, _Radius - inner));
                t = t * t * (3.0 - 2.0 * t);
                float a = lerp(_InnerTint, 1.0, t) * _Color.a;
                return fixed4(_Color.rgb, saturate(a));
            }
            ENDCG
        }
    }
}
