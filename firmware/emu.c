// Symulator: rdzen E8051 z czasami CH552, USB (strona komputera), wyswietlacz 8080 i kontrola elektryczna.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
typedef uint8_t u8;typedef uint16_t u16;typedef uint64_t u64;
u8 C[65536],I[256],X[1024],S[256],DF[128];u16 pc;u64 cy;int inirq,verbose;long faults,clash;int probe;
#define A S[0xE0]
#define B S[0xF0]
#define PSW S[0xD0]
#define SP S[0x81]
#define DPTR (S[0x82]|S[0x83]<<8)
static void fault(const char*m){if(faults++<12)printf("BLAD @%04X %.3f ms: %s\n",pc,cy/24000.,m);}
// ---- plytka: ktora nozka jest czym (ustala test) ----
u64 t0rst;int no52;u8 disbv;int nWR=0,nRS=5,nCS=3,nRD=1,nRST=2,bitpin[8]={0,1,2,3,4,5,6,7};
// ---- wyswietlacz ----
u16 fb[480][480];int lcdid=0,slp=1,on=0,cmdv=-1,pn,colmod,inv,madctl;u8 par[8];int cx0,cx1,cy0,cy1,px,py,half;u8 hb;u64 pixels,tData,tWR,tRST;int lWR=1,lRD=1,lRST=1;u8 lastbus;int rdidx;u8 rdval;int rst_ok;
u8 p1pin(void);int idle8,norst;
static int dbus(u8 v){int r=0;for(int i=0;i<8;i++)if(v&(1<<bitpin[i]))r|=1<<i;return r;}
static u8 unbus(u8 v){u8 r=0;for(int i=0;i<8;i++)if(v&(1<<i))r|=1<<bitpin[i];return r;}
static int LW(){return madctl&0x20?480:320;}static int LH(){return madctl&0x20?320:480;}
static void lcdw(int rs,u8 v){
    if(!rst_ok)return;
    if(!rs){cmdv=v;pn=0;rdidx=0;half=0;if(v==1){slp=1;on=0;colmod=0;madctl=0;idle8=0;inv=0;}if(v==0x39)idle8=1;if(v==0x38)idle8=0;if(v==0x11)slp=0;if(v==0x29)on=1;if(v==0x28)on=0;if(v==0x21)inv=1;if(v==0x20)inv=0;if(v==0x2C){px=cx0;py=cy0;}return;}
    if(cmdv==0x2C){if(!half){hb=v;half=1;}else{half=0;if(colmod!=0x55)fault("piksele przed ustawieniem formatu");if(px<480&&py<480)fb[py][px]=hb<<8|v;pixels++;if(++px>cx1){px=cx0;if(++py>cy1)py=cy0;}}return;}
    if(pn<8)par[pn]=v;pn++;
    if(cmdv==0x2A&&pn==4){cx0=par[0]<<8|par[1];cx1=par[2]<<8|par[3];if(cx1>=LW()||cx0>cx1)fault("zle okno X");}
    if(cmdv==0x2B&&pn==4){cy0=par[0]<<8|par[1];cy1=par[2]<<8|par[3];if(cy1>=LH()||cy0>cy1)fault("zle okno Y");}
    if(cmdv==0x51)disbv=v;if(cmdv==0x3A)colmod=v;if(cmdv==0x36)madctl=v;
}
static u8 lcdr(void){if(rdidx==1&&(cmdv==0x52||cmdv==0x0B||cmdv==0x0C)){rdidx++;return cmdv==0x52?(no52?0:disbv):cmdv==0x0B?madctl:colmod;}static const u8 a[4]={0,0,0x94,0x88},b[4]={0,0,0x77,0x96};u8 r=0;if(cmdv==0xD3&&rdidx<4)r=lcdid?b[rdidx]:a[rdidx];else if(cmdv==0x04&&rdidx<4)r="\0\x54\x80\x66"[rdidx];rdidx++;return r;}
static int P3b(int n){return S[0xB0]>>n&1;}
static void pins(void){ // po kazdej zmianie P1/P3/trybow
    int wr=P3b(nWR),rd=P3b(nRD),cs=P3b(nCS),rs=P3b(nRS),rst=P3b(nRST);
    if(S[0x90]!=lastbus){tData=cy;lastbus=S[0x90];}
    if(cy-t0rst>400){ // po pierwszych instrukcjach nic nie moze wystawiac 5 V
        if(S[0x92]!=0xFF||S[0x93])fault("P1 moze podac 5 V na wyswietlacz");
        if((S[0x96]&0x2F)!=0x2F||(S[0x97]&0x2F))fault("P3 moze podac 5 V na wyswietlacz");}
    if(!rst&&lRST)tRST=cy;if(rst&&!lRST&&!norst){rst_ok=cy-tRST>=240;slp=1;on=0;cmdv=-1;colmod=0;madctl=0;idle8=0;}
    if(!wr&&lWR){if(tWR&&cy-tWR<4)fault("za krotki odstep miedzy zapisami");}
    if(wr&&!lWR){if(cy-tData<4)fault("dane za pozno przed zapisem");tWR=cy;if(!cs&&rst){if(!rd&&probe)clash++;else if(!rd)fault("zapis w trakcie odczytu");lcdw(rs,dbus(S[0x90]));}}
    if(!rd&&lRD&&!cs&&rst){rdval=lcdr();if(S[0x90]!=0xFF&&probe)clash++;else if(S[0x90]!=0xFF)fault("procesor i wyswietlacz nadaja naraz");}
    lWR=wr;lRD=rd;lRST=rst;
}
u8 p1pin(void){u8 v=S[0x90];if(!lRD&&!P3b(nCS)&&P3b(nRST)&&rst_ok)v&=unbus(rdval);return v;}
// ---- USB, strona komputera ----
typedef struct{int ep,pid,n;u8 d[64];int res;}Tx; // pid 0=OUT 2=IN 3=SETUP; res 0 czeka 1 ACK 2 STALL
u8 usbfg;int uisst,rxlen;u64 naks;
static int trans(Tx*t,int*tog){ // jedna proba; zwraca 1 ACK, 0 NAK, 2 STALL, -1 brak odpowiedzi
    if(!(S[0xE2]&0x20)||!(S[0xD1]&1)){return -1;}
    if(usbfg&2)return 0;
    u8 ct=t->ep==0?S[0xDC]:t->ep==1?S[0xD2]:S[0xD4];
    if(t->pid==3){memcpy(X,t->d,8);S[0xDC]&=~0;rxlen=8;uisst=0x30|0x40;usbfg|=2;return 1;}
    if(t->pid==0){int r=ct>>2&3;if(r==2)return 0;if(r==3)return 2;
        int rt=ct>>7;int ok=rt==*tog;int base=t->ep==0?0:0x100+(rt&&S[0xEB]&1?64:0);
        if(t->ep==0)base=0;for(int i=0;i<t->n;i++)X[base+i]=t->d[i];rxlen=t->n;uisst=t->ep|(ok||t->ep==0?0x40:0);usbfg|=2;
        if(t->ep&&ok&&(ct&0x10))S[0xD4]^=0x80;*tog^=1;return 1;}
    int r=ct&3;if(r==2)return 0;if(r==3)return 2;
    int tt=ct>>6&1;int base=t->ep==0?0:t->ep==1?0x40:0x100+((S[0xEB]&8)?128:0)+(tt?64:0);
    t->n=t->ep==0?S[0xDD]:t->ep==1?S[0xD3]:S[0xD5];for(int i=0;i<t->n;i++)t->d[i]=X[base+i];if(tt!=*tog)fault("zla kolejnosc odpowiedzi USB");
    uisst=0x20|t->ep|0x40;usbfg|=2;if(t->ep&&(ct&0x10))S[t->ep==1?0xD2:0xD4]^=0x40;*tog^=1;return 1;
}
// Wyscig: paczka przychodzi dokladnie w trakcie instrukcji czytaj-zmien-zapisz na UEP2_CTRL, wiec przelaczenie bufora ginie.
Tx pendT;int*pendTog;int pendOn,pendDone,RACE;long hazards,lost;
static void ws(int a,u8 v);extern int inirq;
static void rmw(int a,u8 old){if(a!=0xD4||inirq||(old>>2&3))return;hazards++;if(RACE&&pendOn&&rand()%RACE==0&&trans(&pendT,pendTog)==1){pendOn=0;pendDone=1;lost++;}}
// ---- SFR ----
u8 safe;u64 wdog,tset;u8 rflag;int boot;
static u8 rs(int a,int latch){
    switch(a){case 0x90:return latch?S[a]:p1pin();case 0xB0:return S[a];case 0xD8:return usbfg;case 0xD9:return uisst;case 0xDB:return rxlen;case 0xA1:return 0x52;
    case 0x86:return 0x40;case 0x8E:return rflag;case 0x88:if((S[0x88]&0x10)&&cy>=tset)S[0x88]|=0x20;return S[0x88];}
    return S[a];}
static void reset(void);
static void ws(int a,u8 v){
    switch(a){
    case 0xA1:safe=v==0x55?1:v==0xAA&&safe==1?2:0;return;
    case 0xB1:if(safe!=2){fault("GLOBAL_CFG bez trybu bezpiecznego");return;}S[a]=v&~0x10;if(v&0x10){boot=2;}return;
    case 0xB9:if(safe!=2){fault("CLOCK_CFG bez trybu bezpiecznego");return;}S[a]=v;return;
    case 0xFF:wdog=cy;return;
    case 0x8C:S[a]=v;tset=cy+12*(65536-(v<<8|S[0x8A]));return;case 0x8A:S[a]=v;tset=cy+12*(65536-(S[0x8C]<<8|v));return;
    case 0x88:S[a]=v;return;
    case 0x86:{int i=S[0x84]>>1;if(S[0x85]!=0xC0)fault("adres pamieci ustawien");if(v==0x8E)rflag=DF[i];else if(v==0x9A){if(!(S[0xB1]&4))fault("zapis ustawien zablokowany");else DF[i]=S[0x8E];}return;}
    case 0x8E:S[a]=v;rflag=v;return;
    case 0xD8:usbfg&=v&0x1F?usbfg&~v:0;return;
    case 0xD4:S[a]=v;return;}
    S[a]=v;if(a==0x90||a==0xB0||a==0x92||a==0x93||a==0x96||a==0x97)pins();}
#define DR(a) ((a)<128?I[a]:rs(a,0))
#define DL(a) ((a)<128?I[a]:rs(a,1))
#define DW(a,v) do{int a_=(a);u8 v_=(v);if(a_<128)I[a_]=v_;else ws(a_,v_);}while(0)
#define R(n) I[(PSW&0x18)+(n)]
static int bit(int b,int l){int a=b<128?0x20+(b>>3):b&0xF8;return (l?DL(a):DR(a))>>(b&7)&1;}
static void setb(int b,int v){int a=b<128?0x20+(b>>3):b&0xF8;if(a==0xD8){if(!v)usbfg&=~(1<<(b&7));return;}u8 x=DL(a);x=v?x|1<<(b&7):x&~(1<<(b&7));DW(a,x);}
#define CYF (PSW>>7)
static void sc(int c){PSW=(PSW&0x7F)|(c?0x80:0);}
static void push(u8 v){I[++SP]=v;if(SP>0xF0)fault("stos");}
static u8 xr(int a){if(a>=1024){fault("odczyt poza pamiecia");return 0;}return X[a];}
static void xw(int a,u8 v){if(a>=1024){fault("zapis poza pamiecia");return;}X[a]=v;}
static void add(u8 v,int c){int r=A+v+c;PSW=(PSW&0x3B)|(r>255?0x80:0)|(((A&15)+(v&15)+c)>15?0x40:0)|(((A^r)&(v^r)&0x80)?4:0);A=r;}
static void sub(u8 v){int c=CYF,r=A-v-c;PSW=(PSW&0x3B)|(r<0?0x80:0)|(((A&15)-(v&15)-c)<0?0x40:0)|(((A^v)&(A^r)&0x80)?4:0);A=r;}
static u8 F(){return C[pc++];}
static void step(void){
    if(!inirq&&(S[0xA8]&0x80)&&(S[0xE8]&4)&&(usbfg&S[0xE1]&7)){push(pc);push(pc>>8);pc=0x43;inirq=1;cy+=5;}
    u16 p0=pc;u8 o=F();int t;int8_t rl;u8 v,a;int base=0,n;
    #define JMP(x,b) do{pc=(x);cy+=(b)+(pc&1);}while(0)
    #define REL(cond,len,b) do{rl=F();if(cond){JMP(pc+rl,b);}else cy+=len;}while(0)
    u8 *src=0;int lo=o&15;
    #define OPV() (lo==4?F():lo==5?(a=F(),DR(a)):lo<8?I[R(lo&1)]:R(lo&7))
    #define OPC() (lo==4||lo==5?2:1)
    if((o&0x1F)==0x01){a=F();JMP((pc&0xF800)|(o&0xE0)<<3|a,3);return;}
    if((o&0x1F)==0x11){a=F();push(pc);push(pc>>8);JMP((pc&0xF800)|(o&0xE0)<<3|a,4);return;}
    if(lo>=4&&(o>>4)!=0)switch(o>>4){
        case 2:cy+=OPC();add(OPV(),0);return;case 3:cy+=OPC();add(OPV(),CYF);return;
        case 4:cy+=OPC();A|=OPV();return;case 5:cy+=OPC();A&=OPV();return;case 6:cy+=OPC();A^=OPV();return;case 9:cy+=OPC();sub(OPV());return;}
    switch(o){
    case 0:cy++;return;case 2:t=F()<<8;t|=F();JMP(t,4);return;case 0x12:t=F()<<8;t|=F();push(pc);push(pc>>8);JMP(t,5);return;
    case 0x22:t=I[SP--]<<8;t|=I[SP--];JMP(t,4);return;case 0x32:t=I[SP--]<<8;t|=I[SP--];JMP(t,4);inirq=0;return;
    case 0x03:A=A>>1|A<<7;cy++;return;case 0x13:t=A&1;A=A>>1|CYF<<7;sc(t);cy++;return;case 0x23:A=A<<1|A>>7;cy++;return;case 0x33:t=A>>7;A=A<<1|CYF;sc(t);cy++;return;
    case 0x04:A++;cy++;return;case 0x14:A--;cy++;return;case 0x05:a=F();DW(a,DL(a)+1);cy+=2;return;case 0x15:a=F();DW(a,DL(a)-1);cy+=2;return;
    case 0x06:case 0x07:I[R(o&1)]++;cy++;return;case 0x16:case 0x17:I[R(o&1)]--;cy++;return;
    case 0x10:{u8 b=F();rl=F();if(bit(b,1)){setb(b,0);JMP(pc+rl,5+(p0&1));}else cy+=3;return;}
    case 0x20:{u8 b=F();REL(bit(b,0),3,5+(p0&1));return;}case 0x30:{u8 b=F();REL(!bit(b,0),3,5+(p0&1));return;}
    case 0x40:REL(CYF,2,4);return;case 0x50:REL(!CYF,2,4);return;case 0x60:REL(!A,2,4);return;case 0x70:REL(A,2,4);return;case 0x80:rl=F();JMP(pc+rl,4);return;
    case 0x42:a=F();DW(a,DL(a)|A);cy+=2;return;case 0x43:a=F();v=F();{u8 q=DL(a);rmw(a,q);DW(a,q|v);}cy+=3;return;
    case 0x52:a=F();{u8 q=DL(a);rmw(a,q);DW(a,q&A);}cy+=2;return;case 0x53:a=F();v=F();{u8 q=DL(a);rmw(a,q);DW(a,q&v);}cy+=3;return;
    case 0x62:a=F();DW(a,DL(a)^A);cy+=2;return;case 0x63:a=F();v=F();DW(a,DL(a)^v);cy+=3;return;
    case 0x72:a=F();sc(CYF|bit(a,0));cy+=2;return;case 0xA0:a=F();sc(CYF|!bit(a,0));cy+=2;return;case 0x82:a=F();sc(CYF&bit(a,0));cy+=2;return;case 0xB0:a=F();sc(CYF&!bit(a,0));cy+=2;return;
    case 0x73:JMP(DPTR+A,3+(p0&1));return;case 0x74:A=F();cy+=2;return;case 0x75:a=F();v=F();cy+=3;DW(a,v);return;case 0x76:case 0x77:I[R(o&1)]=F();cy+=2;return;
    case 0x83:A=C[(u16)(pc+A)];cy+=5+(p0&1);return;case 0x93:A=C[(u16)(DPTR+A)];cy+=5+(p0&1);return;
    case 0x84:if(B){t=A/B;B=A%B;A=t;PSW&=0x7B;}cy+=4;return;case 0xA4:t=A*B;A=t;B=t>>8;PSW=(PSW&0x7B)|(t>255?4:0);cy++;return;
    case 0x85:{u8 s=F();a=F();cy+=3;DW(a,DR(s));return;}case 0x86:case 0x87:a=F();cy+=2;DW(a,I[R(o&1)]);return;
    case 0x90:S[0x83]=F();S[0x82]=F();cy+=3;return;case 0x92:a=F();cy+=2;setb(a,CYF);return;case 0xA2:a=F();sc(bit(a,0));cy+=2;return;
    case 0xA3:t=DPTR+1;S[0x82]=t;S[0x83]=t>>8;cy++;return;case 0xA6:case 0xA7:a=F();I[R(o&1)]=DR(a);cy+=2;return;
    case 0xB2:a=F();cy+=2;setb(a,!bit(a,1));return;case 0xB3:sc(!CYF);cy++;return;
    case 0xB4:v=F();t=A;sc(t<v);REL(t!=v,3,5);return;case 0xB5:v=F();v=DR(v);t=A;sc(t<v);REL(t!=v,3,5+(p0&1));return;case 0xB6:case 0xB7:v=F();t=I[R(o&1)];sc(t<v);REL(t!=v,3,5);return;
    case 0xC0:a=F();push(DR(a));cy+=2;return;case 0xD0:a=F();v=I[SP--];cy+=2;DW(a,v);return;
    case 0xC2:a=F();cy+=2;setb(a,0);return;case 0xD2:a=F();cy+=2;setb(a,1);return;case 0xC3:sc(0);cy++;return;case 0xD3:sc(1);cy++;return;
    case 0xC4:A=A<<4|A>>4;cy++;return;case 0xC5:a=F();v=DR(a);DW(a,A);A=v;cy+=2;return;case 0xC6:case 0xC7:v=I[R(o&1)];I[R(o&1)]=A;A=v;cy++;return;
    case 0xD5:a=F();v=DL(a)-1;DW(a,v);REL(v,3,5+(p0&1));return;case 0xE0:A=xr(DPTR);cy++;return;case 0xF0:xw(DPTR,A);cy++;return;
    case 0xE2:case 0xE3:A=xr(S[0xA0]<<8|R(o&1));cy++;return;case 0xF2:case 0xF3:xw(S[0xA0]<<8|R(o&1),A);cy++;return;
    case 0xE4:A=0;cy++;return;case 0xF4:A=~A;cy++;return;case 0xE5:a=F();A=DR(a);cy+=2;return;case 0xF5:a=F();cy+=2;DW(a,A);return;case 0xE6:case 0xE7:A=I[R(o&1)];cy++;return;case 0xF6:case 0xF7:I[R(o&1)]=A;cy++;return;}
    n=o&7;switch(o&0xF8){
    case 0x08:R(n)++;cy++;return;case 0x18:R(n)--;cy++;return;case 0x78:R(n)=F();cy+=2;return;case 0x88:a=F();cy+=2;DW(a,R(n));return;case 0xA8:a=F();R(n)=DR(a);cy+=2;return;
    case 0xB8:v=F();t=R(n);sc(t<v);REL(t!=v,3,5);return;case 0xC8:v=R(n);R(n)=A;A=v;cy++;return;case 0xD8:v=--R(n);REL(v,2,4+(p0&1));return;case 0xE8:A=R(n);cy++;return;case 0xF8:R(n)=A;cy++;return;}
    printf("nieznana instrukcja %02X @%04X\n",o,p0);exit(2);
}
static void reset(void){memset(S,0,256);memset(I,0xA5,256);SP=7;S[0x90]=S[0xB0]=0xFF;S[0x92]=S[0x93]=S[0x96]=S[0x97]=0xFF;S[0xB9]=0x83;pc=0;inirq=0;usbfg=0;wdog=cy;t0rst=cy;boot=0;}
int restarts;
static void runto(u64 t){while(cy<t&&boot!=1){if(pc==0x3800){boot=1;return;}step();if((S[0xB1]&1)&&cy-wdog>65536ull*256){fault("straznik zresetowal program");reset();}if(boot==2){restarts++;reset();}}if(boot==1)cy=t;}
#include "test.c"
