Shader "Skp/UI/Title Label Ivory"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Fragment { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            sampler2D _MainTex;

            Fragment vert(Vertex v)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(v.position);
                output.uv = v.uv;
                output.color = v.color;
                return output;
            }

            fixed4 frag(Fragment input) : SV_Target
            {
                fixed ink = 1.0 - tex2D(_MainTex, input.uv).r;
                return fixed4(input.color.rgb, ink * input.color.a);
            }
            ENDCG
        }
    }
}
