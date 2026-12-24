Shader "Escape/GlassRim"
{
    // Additive UI shader for the worn rim of the glass buttons. The rim sprite already carries the
    // shape and the wear; this shader adds a slow highlight that travels along the border and is
    // fully controlled by the Image colour (alpha) and the parameters below.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SweepSpeed ("Sweep Speed", Float) = 0.12
        _SweepWidth ("Sweep Width", Range(0.01, 0.6)) = 0.16
        _SweepStrength ("Sweep Strength", Range(0, 3)) = 0.9
        _BaseGlow ("Base Glow", Range(0, 3)) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _SweepSpeed;
            float _SweepWidth;
            float _SweepStrength;
            float _BaseGlow;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.texcoord) * i.color;

                float pos = frac(_Time.y * _SweepSpeed);
                float bandDist = abs(i.texcoord.x - pos);
                bandDist = min(bandDist, 1.0 - bandDist);
                float band = saturate(1.0 - bandDist / max(_SweepWidth, 0.001));
                band = band * band;

                float glow = _BaseGlow + band * _SweepStrength;
                tex.rgb *= glow;
                tex.a *= glow;
                return tex;
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
}
