Shader "LegendsAscend/PortalAturdimiento"
{
 Properties { _MainTex("Vista",2D)="black"{} }
 SubShader
 {
  Tags {"Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True"}
  ZWrite Off ZTest Always Cull Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float4 _MainTex_TexelSize;
   float4 _Pulse; // desenfoque, apertura, luz de impacto, tiempo
   struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   V vert(appdata_base a){V o;o.pos=UnityObjectToClipPos(a.vertex);o.uv=a.texcoord.xy;return o;}
   half4 frag(V i):SV_Target
   {
    float2 q=i.uv-.5;
    float r=dot(q,q);
    float k=_Pulse.x*(.65+2.4*r);
    float2 d=abs(_MainTex_TexelSize.xy)*k*5;
    float2 uv=i.uv+q*(.005*k*sin(_Pulse.w*4+5*r));
    half3 c=tex2D(_MainTex,uv).rgb*4;
    c+=2*(tex2D(_MainTex,uv+float2(d.x,0)).rgb+tex2D(_MainTex,uv-float2(d.x,0)).rgb);
    c+=2*(tex2D(_MainTex,uv+float2(0,d.y)).rgb+tex2D(_MainTex,uv-float2(0,d.y)).rgb);
    c+=tex2D(_MainTex,uv+d).rgb+tex2D(_MainTex,uv-d).rgb;
    c+=tex2D(_MainTex,uv+float2(-d.x,d.y)).rgb+tex2D(_MainTex,uv+float2(d.x,-d.y)).rgb;
    c*=.0625;
    c=lerp(c,tex2D(_MainTex,uv+float2(.009*k,-.002*k)).rgb,.18*saturate(k));
    c=lerp(c,dot(c,half3(.3,.59,.11))*half3(.72,.91,1.09),.3);
    float lids=abs(q.y+.019*sin(6*q.x+_Pulse.w))+q.x*q.x*.5;
    float open=smoothstep(-.01,.17,_Pulse.y*.82-lids)*saturate(_Pulse.y*4);
    c=(c+half3(.44,.62,.75)*_Pulse.z)*open*max(.08,1-1.86*r);
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
