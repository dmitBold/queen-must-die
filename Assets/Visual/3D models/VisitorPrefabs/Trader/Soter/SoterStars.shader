Shader "Day Visitors/Soter luminous weave" {
 Properties {
  _Cloth("Fabric",Color)=(.1,.08,.13,1)
  [HDR] _A("Thread",Color)=(1,.46,.08,1)
  [HDR] _B("Glint",Color)=(1,.92,.47,1)
  _Emission("Emission",Range(0,5))=1.15
  _Speed("Shimmer speed",Range(0,4))=.85
 }
 SubShader {
 Tags { "RenderType"="Opaque" }
 Pass {
 Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.5
 #include "UnityCG.cginc"
 float4 _Cloth,_A,_B;
 float _Emission,_Speed;
 struct Input {float4 pos:POSITION;float3 n:NORMAL;float4 rest:TEXCOORD2;};
 struct Data {float4 pos:SV_POSITION;float3 n:TEXCOORD0;float4 r:TEXCOORD1;};
 Data vert(Input v){Data o;o.pos=UnityObjectToClipPos(v.pos);o.n=UnityObjectToWorldNormal(v.n);o.r=v.rest;return o;}
 float ink(float d,float w){
  float a=max(.0005,min(.005,fwidth(d)*.65));
  return .87*(1-smoothstep(w-a,w+a,abs(d)))+.27*exp(-abs(d)*95);
 }
 float rep(float x,float stepSize){return (frac(x/stepSize+.5)-.5)*stepSize;}
 float star(float2 p){p=abs(p);return saturate(1-length(p)/.025-abs(p.x*p.y)*14000);}
 // The design was authored in gamma space. Keep its palette in linear projects.
 float4 outputColor(float3 c){
 #ifndef UNITY_COLORSPACE_GAMMA
 c=GammaToLinearSpace(c);
 #endif
 return float4(c,1);
 }
 float4 frag(Data i):SV_Target{
 // TEXCOORD2 holds rest coordinates and the surface index (robe, hat, body).
 float3 p=i.r.xyz;
 float light=.43+.64*saturate(dot(normalize(i.n),normalize(float3(-.42,.72,.61))));
 if(i.r.w>1.5){
 if(p.y>.64 && p.y<1.17) discard;
 if(p.y>1.694 && abs(p.x)<.16)return float4(0,0,0,1);
 return outputColor(float3(.16,.135,.16)*light);}
 bool hat=i.r.w>.5;
 float x=abs(p.x), y=p.y,r=length(p.xz), ang=atan2(p.x,-p.z+.000001);
 float u=ang*.19;
 float d=1;float m=0;float detail=0;
 float wave=_Time.y*_Speed;
 float2 q=float2(p.x,y-1.46);
 if(hat){
 float b=abs(rep(ang,6.283185/16));
 float tip=y-1.89;
 float edge=r-.458;
 d=min(abs(edge),abs(edge+.037));
 {
 m=star(float2(b*r,r-.31))*2+ink(r-.24-.022*sin(ang*4),.002);
 detail=ink(rep(ang-tip,6.283185/8)*r,.002);
 }
 if(r<.032){detail=0;m=0;}
 }else if(x>.28 && y>1.4){
 d=min(abs(x-.805),abs(x-.74));
 m=ink(abs(x-.77)+abs(rep(atan2(p.z-.05,y-1.63)*.09,.074))-.024,.0028);
 detail=ink(x-.46,.003);
 }else{
 float hem=y-.438;
 float trim=min(abs(y-.359),abs(y-.486));
 d=min(trim,abs(y-.508));
 {
 float v=y-1.38;
 float orbit=length(float2(q.x*.79,v*1.34));
 m=max(ink(orbit-.105,.0028),ink(length(float2(q.x*1.28,v*.85))-.105,.0028));
 m=max(m,star(float2(q.x,v)*.33)*1.6);
 float path=u-.079*sin(10*y);
 if(y<1.25&&y>.51){
 detail=ink(path,.002);m=max(m,star(float2(path,rep(y-.54,.116)))*2);
 m=max(m,ink(path+.028,.0018)*.6);}
 if(y<.485&&y>.36){m=star(float2(rep(u,1.193805/12),hem))*2;detail=ink(abs(hem)+abs(rep(u,1.193805/12))-.048,.002);}
 float dust=frac(sin(dot(floor(float2(u,y)*31),float2(13.12,59.4)))*4317.18);
 if(dust>.91)detail=max(detail,star(float2(frac(u*31)-.5,frac(y*31)-.5)*.064));
 }}
 float thread=max(max(saturate(m),detail*.73),ink(d,.003));
 float glow=exp(-d*92)*.19;
 float shine=.5+.5*cos(6.2*y+3.5*p.x+2*p.z-wave*2.7);
 float3 tint=lerp(_A.rgb,_B.rgb,shine*shine);
 float rim=pow(1-saturate(abs(normalize(i.n).z)),3);
 float3 baseColor=_Cloth.rgb;
 #ifndef UNITY_COLORSPACE_GAMMA
 baseColor=LinearToGammaSpace(baseColor);
 #endif
 float3 fabric=baseColor*(light+.18)+rim*.058;
 return outputColor(fabric+(thread+glow)*tint*(.16*light+_Emission*(.72+.52*shine)));
 }
 ENDCG
 }
 }
}
