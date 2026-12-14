Shader "LegendsAscend/Zoe/Arcana"
{
 Properties { _Tint("Color",Color)=(1,1,1,1) _Kind("Kind",Float)=0 _Seed("Seed",Float)=0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+25" "RenderType"="Transparent" }
  Pass
  {
   Cull Off ZWrite Off Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Attributes { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
   struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
   CBUFFER_START(UnityPerMaterial)
   float4 _Tint; float _Kind; float _Seed;
   CBUFFER_END
   V vert(Attributes v){V o;o.pos=TransformObjectToHClip(v.vertex.xyz);o.uv=v.uv;return o;}
   float ringLine(float x,float w){return 1-smoothstep(w,w+max(fwidth(x),.002),abs(x));}
   float valueNoise(float2 p){
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    float4 n=dot(i,float2(17,59))+float4(0,17,59,76);
    n=frac(sin(n)*4647.31);return lerp(lerp(n.x,n.y,f.x),lerp(n.z,n.w,f.x),f.y);
   }
   float4 frag(V input):SV_Target
   {
    float2 p=input.uv*2-1;
    float r=length(p), t=_Time.y+_Seed;
    float a=atan2(p.y,p.x+1e-6);
    float3 c=_Tint.rgb;float3 rgb=0;float alpha=0;
    if(_Kind<.5) // stellar core surrounded by two irregular filaments
    {
     float s=sin(a*5+t*8)*.025+sin(11*a-5*t)*.014;
     float d=r-.53+s;
     float n=valueNoise(p*6+float2(t*3,-t*2));
     float arc=ringLine(d,.014)+ringLine(d+.09*sin(a*3-t*6)+.075,.006);
     float glow=pow(saturate(1-r),2);
     float crosslight=exp(-abs(p.y)*58)*saturate(1-r);
     alpha=(1-smoothstep(.46,.55,r))*.94;
     rgb=c*(.05+glow*.6+arc*2.4+exp(-abs(d)*14)*1.6+n*n*alpha*.64+crosslight*3);
     rgb+=float3(1,.86,1)*(arc*.7+pow(saturate(1-r*3),3)*4);
     rgb*=1-smoothstep(.8,1,r);
    }
    else if(_Kind<1.5) // concentric runes
    {
     float q=a*12+t;
     float band=ringLine(r-.84,.009)+ringLine(r-.9,.004)+ringLine(r-.61,.005);
     float teeth=ringLine(r-.735,.06)*step(.82,cos(q*4));
     float diamond=ringLine(abs(frac(q/6.283185)-.5)*.38+abs(r-.72)-.088,.008);
     float crest=ringLine(r-.51-.12*abs(cos(a*3-t)),.007);
     float hot=band+teeth+diamond+crest;
     rgb=c*(hot*1.7+exp(-abs(r-.84)*17)*.48)+hot*.38;
    }
    else if(_Kind<2.5) // torn outer shock front
    {
     float n=valueNoise(p*5+t)+valueNoise(p*18-t)*.38;
     float d=r-.71-.105*n;
     float hot=ringLine(d,.01);
     rgb=c*(exp(-abs(d)*15)*(1+n)+hot+ringLine(d+.05,.004))+.85*hot;
    }
    else if(_Kind<3.5) // column
    {
     float f=abs(p.x)*(1.15-.43*p.y);
     float v=valueNoise(float2(p.x*12,p.y*2-t*8));
     float hot=exp(-f*9);
     rgb=(c*(hot*4+exp(-f*3)*v*1.8)+hot*hot*3)*(1-smoothstep(.48,1,p.y))*(1-smoothstep(.6,1,f));
    }
    else if(_Kind<4.5) // flash and sparks
    {
     float h=pow(saturate(1-r),3);
     rgb=(c*3+h*2)*h;
    }
    else if(_Kind<5.5) // lightning travelling along a ribbon
    {
     float x=input.uv.x;
     float f=p.y-(valueNoise(float2(x*10,floor(t*22)))-.5)*.74-(valueNoise(float2(x*37,floor(t*22)))-.5)*.38;
     rgb=(c*(exp(-abs(f)*7)*3+ringLine(f,.018))+.85*ringLine(f,.018))*saturate(8*x)*saturate(8-8*x);
    }
    else if(_Kind<6.5) // maintain contrast around the reticle
    {
     float edge=smoothstep(.12,1.18,r);
     float density=saturate(_Tint.a*(.82+.245*edge));
     return float4(lerp(float3(.009,.004,.028),float3(.001,.0004,.005),edge)*density,density);
    }
    else if(_Kind<7.5) // turbulent plasma around the shock front
    {
     float2 polar=float2(a*3,r*16);
     float n=valueNoise(polar+float2(t*4,-t*5))+.45*valueNoise(polar*3-t*7);
     float d=abs(r-.74-.07*(n-.65));
     float rim=exp(-d*27);
     float haze=exp(-d*9);
     rgb=(c*(rim*2+haze*n*1.5)+rim*rim*.64)*(1-smoothstep(.87,1,r));
     alpha=saturate(haze*.9);
    }
    else if(_Kind<8.5) // dark vortex with spiralling filaments
    {
     float arm=sin(a*3+13*r-t*9+valueNoise(p*6+t)*2);
     float n=valueNoise(p*8-t*2);
     alpha=1-smoothstep(.34,.64,r);
     float rim=exp(-abs(r-.36-.035*arm)*24);
     rgb=(rim*(c*2+.21)+c*pow(saturate(arm),3)*n*2.5)*smoothstep(.21,.36,r)*(1-smoothstep(.55,1,r));
    }
    else if(_Kind<9.5) // beam with a broad, flaring mouth
    {
     float x=input.uv.x;
     float d=abs(p.y)/(.075+.92*x);
     float gate=smoothstep(0,.07,x)*(1-smoothstep(.52,1,x));
     float striation=.65+.35*valueNoise(float2(p.y*25/(x+.12),t*4-x*3));
     float body=1-smoothstep(.32,.49,d);
     rgb=(body*(c*2.3+.52)*striation+c*1.4*exp(-3*d)+exp(-14*d)*2.1)*gate;
    }
    else if(_Kind<10.5) // electric currents inside the spheres
    {
     float n=valueNoise(p*6+t*2)+.34*valueNoise(p*14-t*3);
     float ball=1-smoothstep(.54,.62,r);
     float warp=sin(a*3+12*r+t*6+n*5);
     float veins=pow(saturate(warp),8)*ball;
     float rim=exp(-abs(r-.57-.035*warp)*27);
     float bolt=0;
     for(int k=0;k<3;k++){
      float f=p.y-(k-1)*.26-(valueNoise(float2(p.x*8+k*53,floor(t*15)))-.5)*.33-.09*sin(7*p.x+t*6+k);
      bolt+=exp(-abs(f)*79);
     }
     rgb=c*(.06+veins*1.25+rim*1.6+ball*n*.21)+rim*.22+(c*2.14+.74)*bolt*ball;
     alpha=ball*.97;
    }
    else if(_Kind<11.5) // band on a cylindrical mesh
    {
     float y=p.y+.18*sin(p.x*12.566+t*7)+.08*sin(p.x*25.133-t*8);
     float n=valueNoise(float2(p.x*19+t*5,y*4-t*3));
     float band=1-smoothstep(.48,.83,abs(y));
     float rim=exp(-abs(abs(y)-.45)*14);
     rgb=(c*(.14+rim*2+pow(n,3)*1.9)+rim*.28)*band;
     alpha=band*.96;
    }
    else // luminous rotating fractures in the ground
    {
     float n=valueNoise(p*6-t*.8)+.5*valueNoise(p*13+t);
     float f=abs(sin(a*15+n*4+3*r));
     float cracks=exp(-f*10)*smoothstep(.33,.62,r);
     rgb=(c*(.23+n*n*.85+cracks)+float3(.51,.12,1)*pow(saturate(1-r*1.9),2)*4)*(1-smoothstep(.68,1,r));
    }
    return float4(rgb,alpha)*_Tint.a;
   }
   ENDHLSL
  }
 }
}
