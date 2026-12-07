Shader "Skp/UI/Title Logo"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Fragment
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            sampler2D _MainTex;

            Fragment vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(Fragment input) : SV_Target
            {
                half4 sprite = tex2D(_MainTex, input.uv);
                // Soften the brown fringe while retaining the opaque lettering and a little of its glow.
                half edge = lerp(0.2h, 1.0h, smoothstep(0.25h, 0.82h, sprite.a));
                half alpha = sprite.a * edge * input.color.a;
                return half4(sprite.rgb * input.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
