export const vertexShader = `#version 300 es
void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0,1);}`;

export const fragmentShader = `#version 300 es
precision highp float;
uniform vec2 R; uniform float T, D;
uniform sampler2D C, N, M;
uniform vec4 O, NR;
uniform vec3 kc, rc, wc;
uniform float key, rim, wall, spot, beam, num, amb, sat, kx, rx;
uniform vec2 ptr;
uniform float panel, bare;
out vec4 o;
float h(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float vn(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y);}
vec4 obj(vec2 p,float l){vec2 u=vec2((p.x-O.x)/O.z+.5,(p.y-O.y)/O.w+1.);if(u.x<-.3||u.x>1.3||u.y<-.3||u.y>1.3)return vec4(0);vec4 c=textureLod(C,u,l);vec2 e=step(0.,u)*step(u,vec2(1));
  if(l<=2.5)return c*e.x*e.y;
  vec2 w=exp2(l)*.6/vec2(textureSize(C,0)),t=panel>.5?w:vec2(0);
  vec2 k=smoothstep(-w,t,u)*smoothstep(-w,t,1.-u);
  return c*k.x*k.y;}
vec3 relief(vec2 u){
  vec2 z=vec2(textureSize(C,0));
  float l=log2(max(z.x,z.y)*.028);
  vec2 e=exp2(l)/z;
  vec2 g=vec2(textureLod(C,u-vec2(e.x,0),l).a-textureLod(C,u+vec2(e.x,0),l).a,textureLod(C,u-vec2(0,e.y),l).a-textureLod(C,u+vec2(0,e.y),l).a);
  return normalize(vec3(g*1.5,1.));}
void main(){
  vec2 p=vec2(gl_FragCoord.x/D,R.y-gl_FragCoord.y/D);
  float s=R.y;
  vec2 mid=vec2(O.x,O.y-O.w*.52);
  vec2 L=vec2(O.x+kx*s+ptr.x*s*.12,-s*.22);
  vec3 base=vec3(.0021,.0030,.0033);
  vec2 q=(p-mid-vec2(-kx*s*.10,0.))/s;
  float pool=exp(-dot(q,q)/(spot*spot*.13));
  float wide=exp(-dot(q*vec2(.7,1.),q*vec2(.7,1.))/(spot*spot*.5));
  float tex=.82+.18*vn(p/90.)+.05*(vn(vec2(p.x/3.,p.y/140.))-.5);
  vec3 col=base*(.6+.4*wide)+wc*wall*(pool*.95+wide*.22)*tex;
  vec2 nu=vec2((p.x-NR.x)/NR.z+.5,(p.y-NR.y)/NR.w+.5);
  if(nu.x>0.&&nu.x<1.&&nu.y>0.&&nu.y<1.){
    float m=texture(M,nu).a;
    vec2 off=normalize(p-L)*5.;
    float ms=texture(M,nu-off/NR.zw).a;
    col*=1.-.5*ms*(1.-m)*num;
    col+=m*num*(wc*wall*(.35+pool*1.5)+kc*key*.035*pool);
  }
  float sh=obj(p+vec2(kx*s*.16,s*.02),5.2).a;
  col*=1.-.62*clamp(sh,0.,1.)*clamp(key+.2,0.,1.);
  float hz=O.y-O.w*.05;
  float f=smoothstep(hz-s*.05,hz+s*.05,p.y);
  vec2 fq=(p-vec2(O.x,O.y+s*.01))/s*vec2(1.,3.4);
  float fp=exp(-dot(fq,fq)/(spot*spot*.09));
  float fw=exp(-dot(fq*vec2(.6,.8),fq*vec2(.6,.8))/(spot*spot*.3));
  vec3 fl=base*.7+kc*key*(fp*.16+fw*.012)+wc*wall*fw*.45;
  fl*=.94+.12*vn(vec2(p.x/160.,p.y/5.));
  col=mix(col,fl,f);
  float dy=(p.y-O.y)/O.w, dx=(p.x-O.x)/(O.z*.5);
  col*=1.-.9*exp(-dx*dx*1.4-pow(dy/.028,2.));
  col*=1.-.45*exp(-pow((p.x-O.x+kx*s*.28*max(dy*6.,0.))/(O.z*.62),2.)-pow((dy-.045)/.06,2.));
  if(p.y>O.y-2.){
    float l=2.2+dy*14.;
    vec4 r=obj(vec2(p.x+(vn(p/7.)-.5)*3.*dy*8.,2.*O.y-p.y),l);
    col+=pow(r.rgb,vec3(2.2))*r.a*(key*.30*kc+rim*.05*rc)*exp(-dy/.13);
  }
  vec4 c=obj(p,0.);
  if(c.a>.003){
    vec2 u=vec2((p.x-O.x)/O.z+.5,(p.y-O.y)/O.w+1.);
    vec3 n=bare>.5&&panel<.5?relief(u):normalize(texture(N,u).xyz*2.-1.);
    vec3 Ld=normalize(vec3((L-p)/s*vec2(1.,.75),.62));
    float df=max(dot(n,Ld),0.);
    vec3 a=pow(c.rgb/max(c.a,.001),vec3(2.2));
    a*=mix(1.,.5,panel);
    float g=dot(a,vec3(.3,.6,.1));
    a=mix(vec3(g),a,sat);
    vec2 oq=(p-mid)/s;
    float hit=mix(.10,1.,exp(-dot(oq,oq)/(spot*spot*.30)));
    vec3 lit=a*(amb*vec3(.5,.62,.7)+kc*key*hit*(.10+1.75*df));
    float sp=pow(max(dot(reflect(-Ld,n),vec3(0,0,1)),0.),22.);
    lit+=kc*key*hit*sp*(.05+g*.9)*.55;
    vec2 rd=normalize(vec2(rx,-.35));
    float ed=pow(clamp(1.-n.z,0.,1.),1.7)*max(dot(n.xy,rd)*1.35,0.);
    lit+=rc*rim*ed*(.055+a*2.1+g*.6);
    lit+=wc*wall*pow(clamp(1.-n.z,0.,1.),2.)*(.04+a*1.5);
    float dim=bare*(1.-clamp(key,0.,1.));
    lit+=dim*rim*(rc*.55+.12)*(.012+a*.62)*hit;
    col=mix(col,lit,c.a);
  }
  vec2 ax=normalize(mid-L),d=p-L;
  float al=dot(d,ax),ac=abs(d.x*ax.y-d.y*ax.x)/max(al,1.);
  float w=.20*spot+.05;
  float cone=smoothstep(w*1.25,w*.15,ac)*exp(-al/(s*1.05));
  float hz2=.35+.9*vn(p/vec2(260.,170.)+vec2(T*.035,-T*.02))*vn(p/90.-vec2(T*.03,T*.045));
  col+=kc*beam*cone*hz2*.075*(1.-c.a*.55);
  for(int i=0;i<2;i++){
    float z=i==0?74.:128.;
    vec2 g=p/z+vec2(T*.03*(float(i)+1.),-T*.022+sin(T*.1+float(i))*.1);
    vec2 id=floor(g),fr=fract(g)-.5;
    float r=h(id+float(i)*7.);
    vec2 of=vec2(h(id+3.),h(id+9.))-.5;
    float tw=.5+.5*sin(T*(.4+r)+r*40.);
    float dd=length(fr-of*.8)*z;
    col+=kc*beam*cone*step(.62,r)*tw*smoothstep(i==0?1.1:1.9,.2,dd)*.5;
  }
  vec2 v=p/R-.5;
  col*=1.-dot(v,v)*.75;
  col=(col*(1.+col*.12))/(1.+col*.62);
  col=pow(max(col,0.),vec3(1./2.2));
  col+=(h(p*D+fract(T)*61.)-.5)*.018;
  o=vec4(col,1);
}`;
