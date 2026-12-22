// Coordinates are measured in half-widths of the eye, y increases downwards.
float hash(float2 p) {
    float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}
float noise(float2 p) {
    float2 i = floor(p), f = frac(p);
    f = f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
}
float bell(float x) { return exp2(-x*x); }
float ellipse(float2 p, float2 size) { float2 q=p/size; return exp2(-dot(q,q)); }
float band(float x, float w) {return bell(x/w);}
float skin(float2 p) {
    return .44*noise(p*15) + .32*noise(p*43)+.24*noise(p*129);
}

float3 eye(float2 p, float grain, out float rim) {
    float x=p.x, y=p.y;
    float ax=abs(x);
    float taper=saturate(1-x*x);
    float dome=pow(taper,.82);
    float ride=.056*x*x-.044*x-.016*sin(4*x) + .021*bell((x+.85)*11);
    float hinge=ride+.118*dome;
    float wide=aperture * shape;
    float hi=hinge-wide*dome*(.493-.061*x+.04*anger*x)+.046*anger*dome*(1-x);
    float lo=hinge+wide*dome*(.187+.039*x)-.034*anger*dome;
    hi+=.028*gaze.y*dome*aperture;
    lo+=.016*gaze.y*dome*aperture;
    float u=y-hi, v=lo-y;
    float canthus=1-smoothstep(.92,1.04,ax);
    float pores=skin(p*float2(.72,1.35));
    float edgeFade=pow(saturate(1.11-ax),.40);
    float topDist=-u, bottomDist=-v;
    float crease=.045+.096*dome+.012*sin(6*x)+.011*(1-wide);
    float tissue=.49+.94*pores;
    float lineUp=topDist+.005*(pores-.5);
    float lineDown=bottomDist+.009*(pores-.5);
    // Wet margin, raised tarsal plate, orbital crease and lower bag.
    float upper=.34*band(lineUp-.027,.015)+.36*band(lineUp-.059,.038)
               +.23*band(lineUp-crease+.028,.022)+.092*band(lineUp-crease-.064,.06);
    upper*=1-.88*band(lineUp-crease,.012);
    float lower=.69*band(lineDown-.008,.009)+.30*band(lineDown-.028,.017)
               +.26*band(lineDown-.091,.048)+.095*band(lineDown-.155,.073);
    lower*=1-.74*band(lineDown-.06-.016*sin(5*x),.012);
    lower*=1-.68*band(lineDown-.13-.029*sin(4*x),.011);
    // Sparse curved lashes break up the silhouette.
    float lashX=(x - (.38+1.04*x)*topDist - 1.7*topDist*topDist)*58;
    float lashes=pow(abs(cos(lashX*3.14159)),10)*smoothstep(.0,.04,topDist)
        *(1-smoothstep(.035,.18*hash(float2(floor(lashX+.5),9))+.07,topDist));
    upper=upper*(1-.83*lashes)+.18*lashes;
    float lid=(u<0?upper:lower)*edgeFade*tissue;
    lid+=.056*band(y-ride,.055)*band(ax-.98,.13)*tissue;
    lid*=1-smoothstep(.96,1.12,ax);
    rim=saturate(.6*band(min(abs(u),abs(v)),.033)*canthus + lid);
    if(u<=0 || v<=0 || ax>=1 || aperture<.012) {
        return white*lid*lerp(1, smoothstep(.15,.55,lid),softness*.65);
    }
    float2 c=float2(gaze.x*.56, gaze.y*.242);
    float2 d=p-c;
    // Foreshortening of a rotating iris on the globe.
    d.x *= 1+.17*gaze.x*gaze.x;
    d.y *= 1+.10*gaze.y*gaze.y;
    d.x+=d.y*gaze.x*gaze.y*.12;
    float a=atan2(d.y,d.x+.0000001);
    float dist=length(d);
    float warp=1+distortion*(.124*sin(5*a+time*1.35)+.066*sin(9*a-time*2.7)+.042*sin(19*a+.6*time));
    float r=dist/(.365*pulse)*warp;
    float pp=radius*(1+distortion*.105*sin(a*3+time*2.17));
    float border=abs(r-1);
    rim=saturate(rim+band(border,.045)*.68+band(r-pp,.05)*.64);
    float shadow=(.23+.77*smoothstep(-.035,.199,u))*(.62+.38*smoothstep(-.03,.095,v));
    shadow=lerp(1,shadow,shadows);
    float3 col;
    if(r>1) {
        float sclera=.28+.57*sqrt(saturate(1-x*x-y*y*2.9));
        sclera*=.80+.20*pores;
        sclera*=1-.41*band(r-1,.089);
        sclera*=1-.48*smoothstep(.58,1,ax);
        float2 veinUV=float2(x*4,y*26+sin(x*14+y*7)*.81+noise(p*11)*2.1);
        float veins=band(noise(veinUV)-.45,.039)*smoothstep(.32,.92,ax);
        float duct=ellipse(p-float2(-.856,.092),float2(.098,.067));
        float blood=saturate(.39*veins+.52*duct+.45*band(v,.009)+.14*smoothstep(.59,.99,ax));
        col=lerp(white*sclera,accent*.81,blood);
        col+=white*.56*ellipse(p-float2(-.862,.114),float2(.041,.011));
    } else if (r<pp) {
        col=black;
    } else {
        // Fibres stretch between the sphincter and limbus. Noise is sampled
        // on direction vectors to keep the seam at +/- pi invisible.
        float t=saturate((r-pp)/max(.001,1-pp));
        float2 dir=d/max(.00001,dist);
        float n=noise(dir*12+4.1);
        float2 ray=dir*(1.0+.015*sin(t*8+n*4)) + float2(t*.012,n*.019);
        float coarse=noise(ray*22+float2(3.2,t*1.6));
        float fine=noise(ray*(54+detail*68)+float2(t*4,2));
        float strand=abs(sin(a*117+t*3+n*5+.72*sin(8*t+a*13)));
        float coll=.24+.074*sin(a*13)+.17*(n-.5)+.095*(coarse-.5);
        float crypts=band(t-coll,.085);
        float iris=.18+.49*coarse+.24*n;
        iris+=detail*(.37*(fine-.5)+.22*(strand-.57)+.12*(grain-.5)+.36*sin(53*a+n*4+t*1.3));
        iris+=crypts*(.47*coarse+.13)-.19*band(t-coll-0.09,.042);
        iris*=.31+.69*smoothstep(.002,.16,t);
        iris*=1-.84*smoothstep(.73+.11*n,1,t);
        iris+=.14*band(t-.94,.016)*fine+.1*band(t-.048,.014);
        iris*=1.04+.16*dir.y;
        col=irisColor*max(.025,iris);
    }
    col*=shadow*(.34+.66*canthus);
    // Corneal reflection is offset from the pupil and interrupted by the lid.
    float2 h=p-c*.86;
    float shine=ellipse(h+float2(.113,.133),float2(.032,.023))*1.65
        +ellipse(h+float2(.058,.136),float2(.011,.013))*1.23
        +ellipse(h-float2(.184,.164),float2(.041,.009))*.43;
    col+=white*shine*smoothstep(0,.046,u);
    col+=white*.42*band(v-.007,.005)*(pores+.14);
    return col;
}
