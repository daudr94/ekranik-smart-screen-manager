// Auxel: program dla ekranu 3,5" z ukladem CH552T. Napisany od zera.
// ZASADA: linie do wyswietlacza sa tylko zwierane do masy albo puszczane (otwarty dren).
// Wysoki stan (3,3 V) robia oporniki na plytce. Wlaczenie trybu push-pull podaloby na wyswietlacz 5 V.
#include <stdint.h>
__sfr __at(0x90) P1; __sfr __at(0xB0) P3; __sfr __at(0x92) P1_MOD_OC; __sfr __at(0x93) P1_DIR_PU; __sfr __at(0x96) P3_MOD_OC; __sfr __at(0x97) P3_DIR_PU;
__sfr __at(0x87) PCON; __sfr __at(0xA1) SAFE_MOD; __sfr __at(0xB1) GLOBAL_CFG; __sfr __at(0xB9) CLOCK_CFG; __sfr __at(0xFF) WDOG_COUNT;
__sfr __at(0x88) TCON; __sfr __at(0x89) TMOD; __sfr __at(0x8A) TL0; __sfr __at(0x8C) TH0; __sbit __at(0x8D) TF0; __sbit __at(0x8C) TR0;
__sfr __at(0x9B) PWM_DATA2; __sfr __at(0x9D) PWM_CTRL; __sfr __at(0x9E) PWM_CK_SE;
__sfr __at(0x84) ROM_ADDR_L; __sfr __at(0x85) ROM_ADDR_H; __sfr __at(0x86) ROM_CTRL; __sfr __at(0x8E) ROM_DATA_L;
__sfr __at(0xD1) UDEV_CTRL; __sfr __at(0xD2) UEP1_CTRL; __sfr __at(0xD3) UEP1_T_LEN; __sfr __at(0xD4) UEP2_CTRL; __sfr __at(0xD5) UEP2_T_LEN;
__sfr __at(0xD8) USB_INT_FG; __sbit __at(0xD8) UIF_BUS_RST; __sbit __at(0xD9) UIF_TRANSFER; __sbit __at(0xDA) UIF_SUSPEND;
__sfr __at(0xD9) USB_INT_ST; __sfr __at(0xDB) USB_RX_LEN; __sfr __at(0xDC) UEP0_CTRL; __sfr __at(0xDD) UEP0_T_LEN; __sfr __at(0xE1) USB_INT_EN; __sfr __at(0xE2) USB_CTRL; __sfr __at(0xE3) USB_DEV_AD;
__sfr __at(0xE4) UEP2_DMA_L; __sfr __at(0xE5) UEP2_DMA_H; __sfr __at(0xEA) UEP4_1_MOD; __sfr __at(0xEB) UEP2_3_MOD; __sfr __at(0xEC) UEP0_DMA_L; __sfr __at(0xED) UEP0_DMA_H; __sfr __at(0xEE) UEP1_DMA_L; __sfr __at(0xEF) UEP1_DMA_H;
__sbit __at(0xAF) EA; __sbit __at(0xE8+2) IE_USB;

__xdata __at(0x0000) uint8_t e0[64];
__xdata __at(0x0040) uint8_t e1[64];
__xdata __at(0x0100) uint8_t out[128];   // dwie paczki od komputera na zmiane
__xdata __at(0x0180) uint8_t in[128];    // odpowiedz, dwa razy ta sama tresc
__xdata __at(0x0200) uint8_t pk[64];
#define VER 4
// Komorki poza suma kontrolna ustawien: ile razy nowy program probowal ruszyc i ktora wersja potwierdzila, ze dziala.
#define TRY 124
#define GOOD 125
#define CFG 128
__xdata __at(0x0280) uint8_t cfg[CFG];   // 0,1 'A','X'; 2..6 nozki WR RS CS RD RST (numer w P3); 7..14 bit danych -> bit P1; 15..18 MADCTL; 19 inwersja; 20 dlugosc skryptu; 21.. skrypt; 127 suma
#define CTL 0x2F                          // P3.0 1 2 3 5
#define LED 0x10

// ---------- opisy USB: te same, ktorymi przedstawia sie oryginal ----------
__code uint8_t dDev[]={18,1,0x10,1,2,0,0,64,0x86,0x1A,0x22,0x57,0x01,0x90,1,2,3,1};
__code uint8_t dCfg[]={9,2,67,0,2,1,0,0x80,200, 9,4,0,0,1,2,2,1,0, 5,0x24,0,0x10,1, 5,0x24,1,0,1, 4,0x24,2,2, 5,0x24,6,0,1,
 7,5,0x81,3,8,0,64, 9,4,1,0,2,10,0,0,0, 7,5,2,2,64,0,0, 7,5,0x82,2,64,0,0};
__code uint8_t s0[]={4,3,9,4};
__code uint8_t s1[]={12,3,'A',0,'u',0,'x',0,'e',0,'l',0};
__code uint8_t s2[]={26,3,'U',0,'s',0,'b',0,'M',0,'o',0,'n',0,'i',0,'t',0,'o',0,'r',0,' ',0,'A',0};
__code uint8_t s3[]={30,3,'U',0,'S',0,'B',0,'3',0,'5',0,'I',0,'N',0,'C',0,'H',0,'I',0,'P',0,'S',0,'V',0,'2',0};
__xdata uint8_t line[7]={0,0xC2,1,0,0,0,8};

volatile __data uint8_t full; volatile __data uint8_t len[2]; __data uint8_t wrp, rdp;   // zajete paczki
volatile __data uint8_t txBusy, addr, req, typ, left; __code uint8_t * __data src; volatile __bit sendLine; volatile __data uint8_t gen; volatile __bit joined; static __xdata uint8_t cause;

static void epInit(void)
{
    UEP0_DMA_L=0;UEP0_DMA_H=0;UEP1_DMA_L=0x40;UEP1_DMA_H=0;UEP2_DMA_L=0;UEP2_DMA_H=1;
    UEP4_1_MOD=0x40;UEP2_3_MOD=0x0D;      // 1 IN; 2 IN+OUT z podwojnymi buforami
    UEP0_CTRL=0x02;UEP1_CTRL=0x12;UEP2_CTRL=0x12;UEP0_T_LEN=0;UEP1_T_LEN=0;UEP2_T_LEN=0;
    full=0;wrp=rdp=0;txBusy=0;gen++;
}
void usb(void) __interrupt(8) __using(1)
{
    if(UIF_TRANSFER)
    {
        __data uint8_t st=USB_INT_ST&0x3F;
        if(st==2)                          // dane do ekranu: najczestszy przypadek
        {
            if(USB_INT_ST&0x40)            // zgodna kolejnosc paczek (powtorzona pomijamy)
            { len[wrp]=USB_RX_LEN;wrp^=1;full++;if(full>1)UEP2_CTRL=(UEP2_CTRL&0xF3)|0x08; }
        }
        else if(st==0x22){UEP2_CTRL=(UEP2_CTRL&0xFC)|2;UEP2_T_LEN=0;txBusy=0;}
        else if(st==0x21)UEP1_CTRL=(UEP1_CTRL&0xFC)|2;
        else if(st==0x30)                  // SETUP
        {
            __data uint8_t n=0,i;typ=e0[0];req=e0[1];left=e0[7]?255:e0[6];sendLine=0;src=0;
            if((typ&0x60)==0x20){if(req==0x21){for(i=0;i<7;i++)e0[i]=line[i];n=left<7?left:7;}else if(req<0x20||req>0x23)n=0xFF;}
            else if(typ&0x60)n=0xFF;
            else switch(req)
            {
                case 6:
                    i=e0[2];n=0;
                    switch(e0[3]){case 1:src=dDev;n=18;break;case 2:src=dCfg;n=sizeof dCfg;break;case 3:src=i==0?s0:i==1?s1:i==2?s2:s3;n=src[0];break;default:n=0xFF;}
                    if(n!=0xFF){if(left>n)left=n;n=left>64?64:left;for(i=0;i<n;i++)e0[i]=*src++;left-=n;sendLine=1;}
                    break;
                case 5:addr=e0[2];break;
                case 8:e0[0]=1;n=1;break;
                case 0:e0[0]=e0[1]=0;n=2;break;
                case 10:e0[0]=0;n=1;break;
                case 1:if(typ==2){if(e0[4]==2){UEP2_CTRL&=0x73;full=0;wrp=rdp=0;gen++;}else if(e0[4]==0x82)UEP2_CTRL=(UEP2_CTRL&0xBC)|2;else if(e0[4]==0x81)UEP1_CTRL=(UEP1_CTRL&0xBC)|2;}break;
                case 9:UEP1_CTRL=UEP2_CTRL=0x12;full=0;wrp=rdp=0;txBusy=0;gen++;joined=1;break;
                case 3:case 11:break;
                default:n=0xFF;
            }
            if(n==0xFF){req=0xFF;UEP0_CTRL=0xCF;}
            else{UEP0_T_LEN=n;UEP0_CTRL=0xC0;}
        }
        else if(st==0x20)                  // IN 0
        {
            if(sendLine){__data uint8_t n=left>64?64:left,i;for(i=0;i<n;i++)e0[i]=*src++;left-=n;UEP0_T_LEN=n;UEP0_CTRL^=0x40;}
            else{if(req==5&&!(typ&0x60))USB_DEV_AD=addr;UEP0_CTRL=0x82;}
        }
        else if(st==0)                     // OUT 0
        {
            if((typ&0x60)==0x20&&req==0x20&&USB_RX_LEN==7){__data uint8_t i;for(i=0;i<7;i++)line[i]=e0[i];UEP0_T_LEN=0;UEP0_CTRL=0x40|0x80;}
            else UEP0_CTRL=0x82;
        }
        UIF_TRANSFER=0;
    }
    if(UIF_BUS_RST){epInit();USB_DEV_AD=0;UIF_BUS_RST=0;}
    if(UIF_SUSPEND)UIF_SUSPEND=0;
}

// ---------- czas, pamiec ustawien ----------
static void dog(void){WDOG_COUNT=0;}
static void ms(uint8_t n){do{TH0=0xF8;TL0=0x30;TF0=0;while(!TF0);dog();}while(--n);}    // 24 MHz/12: 2000 taktow
static uint8_t flashGet(uint8_t a){ROM_ADDR_H=0xC0;ROM_ADDR_L=a<<1;ROM_CTRL=0x8E;return ROM_DATA_L;}
static void flashPut(uint8_t a,uint8_t v)
{
    if(flashGet(a)==v)return;
    EA=0;SAFE_MOD=0x55;SAFE_MOD=0xAA;GLOBAL_CFG|=4;SAFE_MOD=0;
    ROM_ADDR_H=0xC0;ROM_ADDR_L=a<<1;ROM_DATA_L=v;if(ROM_CTRL&0x40)ROM_CTRL=0x9A;
    SAFE_MOD=0x55;SAFE_MOD=0xAA;GLOBAL_CFG&=~4;SAFE_MOD=0;EA=1;
}

// ---------- wyswietlacz ----------
static __data uint8_t mWR,mRS,mCS,mRD,mRST; static __xdata uint8_t lo[16],hi[16]; static __bit ready;
static uint8_t map(uint8_t v){return lo[v&15]|hi[v>>4];}
static void put(uint8_t v){P1=v;P3&=~mWR;P3|=mWR;}
static void cmd(uint8_t c){P3&=~mRS;put(map(c));P3|=mRS;}
static void dat(uint8_t c){put(map(c));}
static uint8_t get(void)                   // P1 puszczony, wiec wyswietlacz moze bezpiecznie nadawac
{ uint8_t v,r=0,i;P1=0xFF;P3&=~mRD;__asm__("nop\n nop\n nop\n nop\n nop\n nop\n nop\n nop\n nop\n nop\n nop\n nop");v=P1;P3|=mRD;for(i=0;i<8;i++)if(v&(1<<cfg[7+i]))r|=1<<i;return r; }
static __xdata uint16_t W,H; static __xdata uint8_t ori;
static void window(uint16_t x,uint16_t y,uint16_t ex,uint16_t ey)
{ cmd(0x2A);dat(x>>8);dat(x);dat(ex>>8);dat(ex);cmd(0x2B);dat(y>>8);dat(y);dat(ey>>8);dat(ey);cmd(0x2C); }
extern void rle0(uint8_t __xdata *p); extern void rle1(uint8_t __xdata *p); extern void rle2(uint8_t __xdata *p);
extern void rle3(uint8_t __xdata *p); extern void rle5(uint8_t __xdata *p);
static void rle(uint8_t __xdata *p){switch(cfg[2]){case 0:rle0(p);break;case 1:rle1(p);break;case 2:rle2(p);break;case 3:rle3(p);break;case 5:rle5(p);break;}}
static void fill(uint8_t v)                // caly ekran jednym kolorem
{
    uint8_t i;for(i=0;i<63;i+=3){pk[i]=255;pk[i+1]=pk[i+2]=v;}pk[63]=0;
    window(0,0,W-1,H-1);for(i=0;i<57;i++){rle(pk);dog();}pk[0]=0xFF;pk[3]=pk[3]; // 57*2667=152019, zostaje 1581=12*127+57
    pk[36]=0x80|57;pk[39]=0;rle(pk);
}
static void orient(uint8_t o){ori=o&3;W=ori&2?480:320;H=ori&2?320:480;if(ready){cmd(0x36);dat(cfg[15+ori]);}}
static void light(uint8_t v){PWM_DATA2=v;}  // 0 ciemno, 255 jasno
static uint8_t valid(void)
{
    uint8_t i,s=0x5A,m=0,b;if(cfg[0]!='A'||cfg[1]!='X')return 0;
    for(i=0;i<127;i++)s+=cfg[i];if(s!=cfg[127])return 0;
    for(i=2;i<7;i++){b=1<<cfg[i];if(cfg[i]>5||cfg[i]==4||(m&b))return 0;m|=b;}
    for(m=0,i=7;i<15;i++){if(cfg[i]>7)return 0;m|=1<<cfg[i];}
    return m==0xFF&&cfg[20]<=106;
}
static uint8_t use(void)
{
    uint8_t i,k;if(!valid())return 0;
    mWR=1<<cfg[2];mRS=1<<cfg[3];mCS=1<<cfg[4];mRD=1<<cfg[5];mRST=1<<cfg[6];
    for(i=0;i<16;i++){lo[i]=hi[i]=0;for(k=0;k<4;k++)if(i&(1<<k)){lo[i]|=1<<cfg[7+k];hi[i]|=1<<cfg[11+k];}}
    P1=0xFF;P3|=CTL;return 1;
}
static void lcdOn(void)
{
    uint8_t i,n,k;
    P3&=~mRST;ms(15);P3|=mRST;ms(10);P3&=~mCS;
    cmd(0x01);ms(130);                    // nie kazda plytka ma nozke RST, a proby rozpoznania moga zostawic np. tryb 8 kolorow
    for(i=0;i<cfg[20];){cmd(cfg[21+i]);n=cfg[22+i];i+=2;if(n&0x80)ms(n&0x7F);else for(k=0;k<n;k++)dat(cfg[21+i++]);}
    cmd(0x11);ms(125);cmd(0x3A);dat(0x55);cmd(cfg[19]?0x21:0x20);cmd(0x38);ready=1;orient(ori);fill(0);cmd(0x29);ms(20);
    P3_MOD_OC&=~LED;P3_DIR_PU|=LED;       // podswietlenie steruje tranzystorem, nie wyswietlaczem
}

// ---------- polecenia ----------
static void reply(uint8_t sub,uint8_t n)   // tresc jest juz w in[4..]
{
    uint8_t i;in[0]='A';in[1]='X';in[2]=sub;in[3]=n;for(i=0;i<n+4;i++)in[64+i]=in[i];
    for(i=0;txBusy&&i<50;i++)ms(1);EA=0;txBusy=1;UEP2_T_LEN=n+4;UEP2_CTRL&=0xFC;EA=1;
}
static void boot(void)
{ EA=0;USB_INT_EN=0;USB_CTRL=6;UDEV_CTRL=0x80;P1=0xFF;P3|=CTL;ms(100);SAFE_MOD=0x55;SAFE_MOD=0xAA;GLOBAL_CFG&=~1;SAFE_MOD=0;TCON=0;TMOD=0;PWM_CTRL=2;__asm__("mov sp,#0x30\n ljmp 0x3800"); }
static __xdata uint8_t c[16]; static __data uint8_t have; static __data uint8_t mode; static __data uint32_t rest; static __data uint8_t low; static __bit odd,skip,trial; static __xdata uint16_t left10;
static void aux(void)
{
    uint8_t i,n=0;
    switch(c[0])
    {
        case 1:in[4]=VER;in[5]=ready;in[6]=SAFE_MOD;in[7]=P1;in[8]=P3;in[9]=cause;n=6;break;             // wersja
        case 2:if(ready)return;P1=c[1];P3|=CTL;i=c[2]|~CTL;P3&=i;return;                     // zwieranie wybranych linii
        case 3:in[4]=P1;in[5]=P3;n=2;break;
        case 4:if(c[1]<CFG)cfg[c[1]]=c[2];return;
        case 5:for(i=0,n=1;i<CFG;i++)if(i!=TRY&&i!=GOOD){flashPut(i,cfg[i]);if(flashGet(i)!=cfg[i])n=0;}in[4]=n;n=1;break;
        case 6:ready=0;in[4]=use();if(in[4])lcdOn();n=1;break;
        case 7:if(c[1]=='B'&&c[2]=='O'&&c[3]=='O')boot();return;
        case 8:if(!use()){in[4]=0;n=1;break;}n=c[2];if(n>16)n=16;P3&=~mCS;cmd(c[1]);for(i=0;i<n;i++)in[4+i]=get();P3|=mCS;if(ready)P3&=~mCS;break;
        case 12:if(ready||!use()){in[4]=0;n=1;break;}P3&=~mCS;cmd(c[1]);dat(c[2]);P3|=mCS;in[4]=1;n=1;break;   // proba zapisu rejestru
        case 9:if(c[1]<=112){for(i=0;i<16;i++)in[4+i]=cfg[c[1]+i];n=16;}break;
        case 10:if(ready){cmd(c[1]);for(i=0;i<c[3]&&i<1;i++)dat(c[2]);}return;
        default:return;
    }
    reply(c[0],n);
}
static void run(void)
{
    uint16_t x,y,ex,ey;x=((uint16_t)c[0]<<2)|(c[1]>>6);y=((uint16_t)(c[1]&63)<<4)|(c[2]>>4);ex=((uint16_t)(c[2]&15)<<6)|(c[3]>>2);ey=((uint16_t)(c[3]&3)<<8)|c[4];
    if(c[5]>=101&&c[5]<=103&&(c[0]|c[1]|c[2]|c[3]|c[4]))return;                            // restart i zamalowanie tylko w pelnej postaci
    switch(c[5])
    {
        case 211:aux();break;
        case 69:in[4]=VER;in[5]=ready;reply(69,2);break;   // powitanie: fabryczny ekran na nie milczy, my odpowiadamy
        case 101:SAFE_MOD=0x55;SAFE_MOD=0xAA;GLOBAL_CFG|=0x10;while(1);
        case 102:if(ready)fill(255);break;
        case 103:if(ready)fill(0);break;
        case 108:if(ready){cmd(0x28);PWM_CTRL&=~8;P3&=~LED;}break;
        case 109:if(ready){cmd(0x29);PWM_CTRL|=8;}break;
        case 110:light(255-(uint8_t)x);break;
        case 121:orient(c[6]-100);break;
        case 197:case 200:
            if(ex<x||ey<y)break;skip=!ready||ex>=W||ey>=H;                                // takiego obrazu nie rysujemy, ale jego dane tez trzeba odebrac
            if(!skip)window(x,y,ex,ey);if(c[5]==200){mode=2;break;}
            rest=(uint32_t)(ex-x+1)*(ey-y+1)*2;odd=0;mode=1;break;
    }
}
static void packet(uint8_t __xdata *p,uint8_t n)
{
    uint8_t i=0,v;
    if(!n)return;                          // pusta paczka to tylko znacznik konca wysylki w Windows
    if(mode==2){if(!p[0])mode=0;else if(!skip)rle(p);return;}
    if(mode==0&&n==64)return;              // polecenia sa krotkie, wiec pelna paczka to zgubione piksele, nigdy rozkaz
    while(i<n)
    {
        if(mode==1)
        {
            while(i<n&&rest){v=p[i++];if(odd){if(!skip){put(map(v));put(map(low));}odd=0;}else{low=v;odd=1;}rest--;}
            if(!rest)mode=0;continue;
        }
        c[have++]=p[i++];
        if(have==6&&c[5]==121)continue;
        if(have==16||have==6&&c[5]!=121){have=0;run();if(mode==2)return;}
    }
}
// Uruchamia sie przed czymkolwiek innym: po resecie nozki maja slabe podciaganie do 5 V, wiec wylaczamy je od razu.
unsigned char _sdcc_external_startup(void){P1=0xFF;P1_MOD_OC=0xFF;P1_DIR_PU=0;P3_MOD_OC=0xFF;P3_DIR_PU=LED;return 0;}
void main(void)
{
    __data uint8_t idle=0,i;cause=PCON&0x30;
    P1=0xFF;P1_MOD_OC=0xFF;P1_DIR_PU=0;P3|=CTL;P3_MOD_OC=0xFF;P3_DIR_PU=LED;               // najpierw bezpieczne nozki
    SAFE_MOD=0x55;SAFE_MOD=0xAA;CLOCK_CFG=(CLOCK_CFG&0xF8)|6;GLOBAL_CFG|=1;SAFE_MOD=0;      // 24 MHz, straznik
    TMOD=1;TCON=0;TR0=1;PWM_CK_SE=4;PWM_DATA2=0;PWM_CTRL=8;
    P3&=~LED;ori=0;W=320;H=480;have=mode=0;ready=0;
    for(i=0;i<CFG;i++)cfg[i]=flashGet(i);
    // Nowy program jest na probie, dopoki komputer go nie rozpozna i nie przepracuje 10 s. Po czterech nieudanych startach
    // (zawieszenie, brak USB) uklad sam przechodzi w tryb wgrywania i Auxel moze przywrocic starsza wersje bez otwierania obudowy.
    i=cfg[TRY];trial=cfg[GOOD]!=VER;cfg[TRY]=cfg[GOOD]=0;left10=10000;joined=0;
    if(trial){if(i>4)i=0;if(i==4){flashPut(TRY,0);boot();}flashPut(TRY,i+1);}
    #ifndef BREAK_USB
    USB_CTRL=0x29;UDEV_CTRL=0x81;
#endif
    epInit();USB_INT_FG=0x1F;USB_INT_EN=7;IE_USB=1;EA=1;
#ifdef BREAK_HANG
    while(1);
#endif
    if(use())lcdOn();
    TH0=0xF8;TL0=0x30;TF0=0;
    while(1)
    {
        dog();
        if(full)
        {
            i=gen;packet(out+(rdp?64:0),len[rdp]);idle=0;
            // UEP2_CTRL wolno ruszyc tylko wtedy, gdy ekran odmawia paczek (full==2). Inaczej paczka przychodzaca w trakcie
            // tej instrukcji traci przelaczenie bufora i od tej pory czytamy nie te dane.
            EA=0;if(i==gen){rdp^=1;if(--full)UEP2_CTRL&=0xF3;}else have=mode=0;EA=1;
        }
        else if(TF0){TH0=0xF8;TL0=0x30;TF0=0;if(idle<250)idle++;if(idle==250){have=0;mode=0;}
            if(trial&&!--left10){if(joined){flashPut(GOOD,VER);flashPut(TRY,0);trial=0;}else{SAFE_MOD=0x55;SAFE_MOD=0xAA;GLOBAL_CFG|=0x10;while(1);}}} // cisza przez 0,25 s konczy urwane polecenie
    }
}
