Shader "Custom/seabottom"
{
	Properties{
		_MainTex("Main Texture", 2D) = "white"
		_Size("Size",float)=173
	}
  SubShader
	{
        
		Tags { 
            "Queue" ="Transparent"
            "RenderType" = "Opaque"
             }
		Pass{

     			Blend SrcAlpha OneMinusSrcAlpha  //OutColor = SrcColor * ScrAlpha + DstColor * (1 - SrcAlpha)
		        CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			sampler2D _MainTex;
			float _Size;
			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv: TEXCOORD0;
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float depth : DEPTH;
				float2 uv: TEXCOORD1;
			};

			v2f vert(appdata v)
			{
				v2f o;
				o.vertex = UnityObjectToClipPos(v.vertex);
				o.depth = -mul(UNITY_MATRIX_MV, v.vertex).z * _ProjectionParams.w; // 相机深度 https://zhuanlan.zhihu.com/p/86368992
				o.uv = v.uv;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{ // 在scene下看 是没效果的， 在game下，可以动态修改相机的far值 观察变化情况.
				float4 c= tex2D(_MainTex, i.uv*_Size);
				if(i.depth>0.4)
				{
					c.a =0;
				}
				else if(i.depth>0.3)
				{
					c.a = pow((1 - i.depth),i.depth*20);
				}
				return c;
			}
			ENDCG
		}
	}
}