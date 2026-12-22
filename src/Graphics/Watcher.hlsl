cbuffer Scene : register(b0) {
    float2 screen; float2 cells;
    float2 center; float halfWidth; float time;
    float2 gaze; float aperture; float radius;
    float3 white; float brightness;
    float3 irisColor; float detail;
    float3 black; float density;
    float3 accent; float contrast;
    float shape; float shadows; float softness; float glow;
    float distortion; float pulse; float anger; float breath;
    float glitch; float vhs; float breakup; float dust;
    float intro; float visibility; float scan; float dark;
    float count; float seed; float protect; float specks;
};
#include "Eye.hlsli"
float4 vs(uint id: SV_VertexID) : SV_Position {
    return float4(id==2?3:-1,id==1?3:-1,0,1);
}
float4 field(float4 pos:SV_Position) : SV_Target {
    float2 cell=floor(pos.xy);
    float2 p=(pos.xy/cells*screen-center)/halfWidth;
    float grain=hash(cell);
    float fizz=hash(cell+floor(time*13));
    float row=hash(float2(cell.y,seed));
    float tear=bell((p.y-.62*sin(seed*76+time*.64))*23);
    p.x+=glitch*(.031*(row-.5)+.105*tear)+vhs*.007*sin(78*p.y+time*4.5);
    float scatter=hash(cell+floor(time*4))*breakup;
    p.y+=scatter*scatter*(grain-.28)*.36;
    p.x+=scatter*scatter*(row-.5)*.23;
    p+=float2(.29*(grain-.5),.28*(row-.5))*(1-smoothstep(.08,.58,intro));
    if(abs(p.x)>1.18 || abs(p.y)>.82) {
        if(grain<.998 || specks<=0) return 0;
    }
    float rim;
    float3 col=eye(p,grain,rim);
    float val=max(col.r,max(col.b,col.g));
    float fade=smoothstep(.014,.014+.089*softness,val);
    float dustMask=grain>.996? specks*bell((frac(time*.083+row)-.5)*7):0;
    col=col*fade + white*(.21*dustMask + dust*.10*saturate(fizz-.73)*3);
    col*=1+vhs*(row-.58)*.44+scan*.34*bell((p.y+1-frac(time*.215)*2)*25);
    col*=1+breath;
    col*=lerp(1,.053+.42*rim+.27*step(.962,grain),dark);
    col*=lerp(1, smoothstep(.0,.81,intro-.36*grain+.34*rim),1-smoothstep(.65,1,intro));
    col*=1-smoothstep(.46,1.01,scatter);
    float luma=max(col.r,max(col.b,col.g));
    if(luma<.008 || visibility<=0) return 0;
    col*=pow(max(.002,luma)*2,contrast-1.19)*brightness*visibility*1.23;
    float level=saturate(sqrt(luma)*1.01+(grain-.5)*.37+breath*.32);
    if(fizz<glitch*.37+breakup*.36) level=row+fizz;
    if(grain>density+.12*level || (dark>.7 && grain>.33+rim*.65) ||
        (intro<.85 && grain>smoothstep(.01,.85,intro+rim*.31))) return 0;
    float index=min(count-1,floor(saturate(level)*count));
    float size=.81+.18*level;
    return float4(min(col,1.35),index+min(.98,size));
}
Texture2D<float4> grid:register(t0);
Texture2D<float> atlas:register(t1);
SamplerState linearClamp:register(s0);
float4 ascii(float4 pos:SV_Position) : SV_Target {
    float2 q=pos.xy/screen*cells;
    float4 glyph=grid.Load(int3(floor(q),0));
    if(glyph.a==0) return float4(0,0,0,1);
    float2 uv=(frac(q)-.5)/max(.5,frac(glyph.a))*.91+.5;
    float2 sampleUV=float2((floor(glyph.a)+clamp(uv.x,.018,.982))/count,saturate(uv.y));
    float ink=atlas.SampleLevel(linearClamp,sampleUV,0);
    float halo=0;
    if(glow>0) {
        float2 offset=float2(.087/count,.062);
        halo=atlas.SampleLevel(linearClamp,sampleUV+offset,0)+atlas.SampleLevel(linearClamp,sampleUV-offset,0)
            +atlas.SampleLevel(linearClamp,sampleUV+float2(-offset.x,offset.y),0)
            +atlas.SampleLevel(linearClamp,sampleUV+float2(offset.x,-offset.y),0);
    }
    float3 rgb=glyph.rgb*(ink*1.44+glow*.20*halo);
    return float4(min(rgb,1-protect*.18),1);
}
