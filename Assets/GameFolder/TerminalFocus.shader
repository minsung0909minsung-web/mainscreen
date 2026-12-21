Shader "UI/TerminalFocus"
{
    Properties { [PerRendererData] _MainTex ("Room", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Output vert(appdata_full v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                half g = tex2D(_MainTex, i.uv).g;
                #ifndef UNITY_COLORSPACE_GAMMA
                    g = LinearToGammaSpace(half3(g,g,g)).g;
                #endif
                // Reverse the phosphor contrast, retaining the painted scan lines.
                half ink = 1 - smoothstep(.13h, .29h, g);
                half3 rgb = lerp(half3(.025,.09,.065) + g * half3(.09,.24,.15), half3(.69,1,.76), ink);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                return half4(rgb * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}
