Shader "Hidden/BokehBlur" {
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader {
        Tags { "RenderType"="Opaque" "Queue"="Transparent+100" }
        LOD 100 ZTest Always ZWrite Off Cull Off
        
        Pass {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float2 uv : TEXCOORD0; float4 vertex : SV_POSITION; };
            
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _BlurRadius; float _BokehThreshold;
            
            v2f vert(appdata v) {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o;
            }
            
            fixed4 frag(v2f i) : SV_Target {
                // Hexagonal sampling pattern for natural bokeh shape
                float2 texel = _MainTex_TexelSize.xy * _BlurRadius;
                fixed4 col = fixed4(0,0,0,0); float totalWeight = 0;
                
                // 7-tap hexagon distribution
                float2 samples[7] = {
                    float2(0,0), float2(1,0), float2(-1,0),
                    float2(0.5, 0.866), float2(-0.5, 0.866),
                    float2(0.5, -0.866), float2(-0.5, -0.866)
                };
                
                for(int j=0; j<7; j++) {
                    float2 offset = samples[j] * texel;
                    fixed4 c = tex2D(_MainTex, i.uv + offset);
                    
                    // CRITICAL: Boost bright pixels to create glowing orbs
                    float brightness = dot(c.rgb, float3(0.299, 0.587, 0.114));
                    float weight = lerp(1.0, 3.0, smoothstep(_BokehThreshold, 0.8, brightness));
                    
                    col += c * weight; totalWeight += weight;
                }
                return col / max(totalWeight, 0.001);
            }
            ENDHLSL
        }
    }
}