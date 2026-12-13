// Draws a white edge around the see-through border of a UI picture.
// The picture needs a few pixels of empty padding for the edge to be drawn in.
Shader "Potter/UIOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline", Color) = (1,1,1,1)
        _Width ("Width in picture pixels", Float) = 3
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _Width;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 picture = tex2D(_MainTex, i.uv) * i.color;
                float near = 0;
                for (int k = 0; k < 16; k++)
                {
                    float angle = k * 0.3926991;
                    float2 offset = float2(cos(angle), sin(angle)) * _Width * _MainTex_TexelSize.xy;
                    near = max(near, tex2D(_MainTex, i.uv + offset).a);
                }
                float edge = saturate(near - picture.a) * _OutlineColor.a * i.color.a;
                float alpha = picture.a + edge * (1 - picture.a);
                fixed3 rgb = alpha > 0 ? (picture.rgb * picture.a + _OutlineColor.rgb * edge * (1 - picture.a)) / alpha : picture.rgb;
                return fixed4(rgb, alpha);
            }
            ENDCG
        }
    }
}
