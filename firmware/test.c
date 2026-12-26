static int tg[3][2],setupT;u64 Q=3000;/* co ile komputer ponawia po odmowie */ u64 SLOT=1320; // 55 us na paczke 64 B
static int xfer(Tx*t,int*tog,int lim){for(;;){int r=trans(t,tog);if(r>0){if(pendTog)pendOn=1;runto(cy+(t->n*8+13+70)*2+60);return r;}naks++;runto(cy+Q);if(!--lim)return r;}}
static int ctrl(u8 ty,u8 rq,u16 v,u16 ix,u16 n,u8*d){Tx t={0,3,8};u8 s[8]={ty,rq,v,v>>8,ix,ix>>8,n,n>>8};memcpy(t.d,s,8);int tog=0;if(xfer(&t,&tog,50)!=1)return -1;runto(cy+2400);tog=1;int got=0;
    if(ty&0x80){while(got<n){Tx q={0,2};int r=xfer(&q,&tog,100);if(r!=1)return -r-1;memcpy(d+got,q.d,q.n);got+=q.n;runto(cy+2400);if(q.n<64)break;}Tx z={0,0,0};tog=1;if(xfer(&z,&tog,100)!=1)return -1;}
    else{if(n){Tx q={0,0,n};memcpy(q.d,d,n);if(xfer(&q,&tog,100)!=1)return -1;runto(cy+2400);}Tx z={0,2};tog=1;int r=xfer(&z,&tog,100);if(r!=1)return -r-1;if(z.n)fault("status nie jest pusty");}
    runto(cy+24000);return got;}
static void busreset(void){usbfg|=1;runto(cy+240000);memset(tg,0,sizeof tg);}
static int wr(const u8*d,int n){while(n>0){Tx t={2,0,n>64?64:n};memcpy(t.d,d,t.n);int m=n-t.n;pendTog=0;if(m>0){pendT.ep=2;pendT.pid=0;pendT.n=m>64?64:m;memcpy(pendT.d,d+t.n,pendT.n);pendTog=&tg[2][0];}int r=1;if(pendDone){pendDone=0;runto(cy+1320);}else r=xfer(&t,&tg[2][0],20000);pendOn=0;if(r!=1){printf("wysylka przerwana %d\n",r);return -1;}d+=t.n;n-=t.n;}return 0;}
static int rd(u8*d){Tx t={2,2};int r=xfer(&t,&tg[2][1],12000000/(int)Q+1);if(r!=1)return -1;memcpy(d,t.d,t.n);return t.n;}
static void c6(int a,int b,int c,int d,int e,int k){u8 x[6]={a,b,c,d,e,k};wr(x,6);}
static void hdr(int x,int y,int ex,int ey,int k){c6(x>>2,(x&3)<<6|y>>4,(y&15)<<4|ex>>6,(ex&63)<<2|ey>>8,ey,k);}
static void setcfg(u8*cf){cf[0]='A';cf[1]='X';cf[2]=nWR;cf[3]=nRS;cf[4]=nCS;cf[5]=nRD;cf[6]=nRST;for(int i=0;i<8;i++)cf[7+i]=bitpin[i];cf[15]=0x48;cf[16]=0x88;cf[17]=0x28;cf[18]=0xE8;cf[19]=1;cf[20]=6;u8 s[]={0xB4,1,2,0xC1,1,0x41};memcpy(cf+21,s,6);u8 z=0x5A;for(int i=0;i<127;i++)z+=cf[i];cf[127]=z;}
static double img(const char*f,int x,int y,int w,int h,u16*px,int fast){ // f: gotowe paczki RLE
    static u8 b[700000];int n=0;u64 t0=cy;hdr(x,y,x+w-1,y+h-1,fast?200:197);
    if(fast){FILE*q=fopen(f,"rb");n=fread(b,1,sizeof b,q);fclose(q);for(int o=0;o+64<=n;o+=64){int i=o;while(i<o+64&&b[i]){int k=b[i]&128?1:b[i];i++;while(k--){b[i]=unbus(b[i]);b[i+1]=unbus(b[i+1]);i+=2;}}}wr(b,n);}else{for(int i=0;i<w*h;i++){b[n++]=px[i];b[n++]=px[i]>>8;}for(int o=0;o<n;o+=3840)wr(b+o,n-o>3840?3840:n-o);}
    while(S[0]|0,I[0]|1){int busy=0;u64 p=pixels;runto(cy+4000);if(pixels==p)break;(void)busy;}return (cy-t0-4000)/24000.;}
static int cmp(u16*px,int x,int y,int w,int h){int b=0;for(int j=0;j<h;j++)for(int i=0;i<w;i++)if(fb[y+j][x+i]!=px[j*w+i])b++;return b;}
int main(int c,char**v){
    FILE*f=fopen(v[1],"r");char l[600];while(fgets(l,600,f)){int n,a,t;sscanf(l+1,"%2x%4x%2x",&n,&a,&t);if(!t)for(int i=0;i<n;i++){int q;sscanf(l+9+2*i,"%2x",&q);C[a+i]=q;}}fclose(f);
    if(c>2&&!strcmp(v[2],"proba")){ // zepsuty program: po ilu startach uklad oddaje sie do ponownego wgrania
        memset(DF,0xFF,128);DF[125]=2;DF[124]=0;reset();int n=0,z=restarts;u64 t0=cy;while(boot!=1&&cy-t0<24000000ull*90){long f0=faults;runto(cy+240000);}
        printf("tryb wgrywania: %s po %.1f s, licznik %d, potwierdzona %d\n",boot==1?"tak":"NIE",(cy-t0)/24e6,DF[124],DF[125]);return boot!=1;}
    srand(atoi(v[2]));if(getenv("RACE"))RACE=atoi(getenv("RACE"));if(c>3)Q=atoi(v[3])*24;lcdid=rand()&1;memset(DF,0xFF,128);
    int p[5]={0,1,2,3,5};for(int i=4;i>0;i--){int j=rand()%(i+1),t=p[i];p[i]=p[j];p[j]=t;}nWR=p[0];nRS=p[1];nCS=p[2];nRD=p[3];nRST=p[4];for(int i=7;i>0;i--){int j=rand()%(i+1),t=bitpin[i];bitpin[i]=bitpin[j];bitpin[j]=t;}
    printf("plytka: WR=3.%d RS=3.%d CS=3.%d RD=3.%d RST=3.%d, sterownik %s, ponawianie co %d us\n",nWR,nRS,nCS,nRD,nRST,lcdid?"ST7796":"ILI9488",(int)(Q/24));
    u8 d[256];reset();runto(cy+2400000);busreset();
    int a=ctrl(0x80,6,0x100,0,64,d);printf("opis urzadzenia: %d B, %02X%02X:%02X%02X\n",a,d[9],d[8],d[11],d[10]);busreset();
    if(ctrl(0,5,9,0,0,0)<0||S[0xE3]!=9)fault("adres USB");a=ctrl(0x80,6,0x200,0,255,d);if(a!=67)fault("opis konfiguracji");a=ctrl(0x80,6,0x303,0x409,255,d);printf("numer: ");for(int i=2;i<a;i+=2)putchar(d[i]);puts("");
    if(ctrl(0,9,1,0,0,0)<0)fault("konfiguracja");u8 lc[7]={0,0xC2,1,0,0,0,8};if(ctrl(0x21,0x20,0,0,7,lc)<0)fault("ustawienia portu");if(ctrl(0xA1,0x21,0,0,7,d)!=7||memcmp(d,lc,7))fault("odczyt ustawien portu");if(ctrl(0x21,0x22,3,0,0,0)<0)fault("DTR");
    // pusty uklad: nic nie rusza wyswietlacza
    if(pixels||rst_ok)fault("ruszyl wyswietlacz bez mapy nozek");hdr(0,0,9,9,197);runto(cy+24000);c6(1,0,0,0,0,211);a=rd(d);printf("wersja: %.2s v%d gotowy=%d uklad=%02X\n",(char*)d,d[4],d[5],d[6]);
    // proba map: komputer sprawdza uklady sygnalow, pytajac o numer sterownika
    probe=1;u8 cf[128]={0};int found=0,tries=0;int perm[120][5],np=0,q[5]={0,1,2,3,5};for(int i=0;i<3125;i++){int e[5],z=i,m=0;for(int k=0;k<5;k++){e[k]=z%5;z/=5;m|=1<<e[k];}if(m==31){for(int k=0;k<5;k++)perm[np][k]=q[e[k]];np++;}}
    int sW=nWR,sR=nRS,sC=nCS,sD=nRD,sT=nRST;u8 real[128]={0};setcfg(real);
    for(int i=0;i<np&&!found;i++){memcpy(cf,real,128);for(int k=0;k<5;k++)cf[2+k]=perm[i][k];u8 z=0x5A;for(int k=0;k<127;k++)z+=cf[k];cf[127]=z;for(int k=0;k<128;k++)if(i==0||(k>=2&&k<7)||k==127)c6(4,k,cf[k],0,0,211);
        c6(2,0xFF,~(1<<cf[6]),0,0,211);runto(cy+48000);c6(2,0xFF,0xFF,0,0,211);runto(cy+240000);c6(8,0xD3,4,0,0,211);a=rd(d);tries++;if(a==8&&(d[6]==0x94&&d[7]==0x88||d[6]==0x77&&d[7]==0x96)){found=1;printf("mapa sygnalow po %d probach: %d%d%d%d%d, sterownik %02X%02X\n",tries,cf[2],cf[3],cf[4],cf[5],cf[6],d[6],d[7]);}}
    probe=0;printf("krotkie zderzenia w czasie prob: %ld\n",clash);if(!found||cf[2]!=sW||cf[3]!=sR||cf[4]!=sC||cf[5]!=sD||cf[6]!=sT)fault("zla mapa");
    c6(6,0,0,0,0,211);a=rd(d);if(d[4]!=1)fault("start wyswietlacza");printf("wyswietlacz: wlaczony=%d format=%02X inwersja=%d\n",on,colmod,inv);
    c6(5,0,0,0,0,211);a=rd(d);if(d[4]!=1||memcmp(DF,cf,124))fault("zapis ustawien");
    norst=1;idle8=1;c6(6,0,0,0,0,211);a=rd(d);if(d[4]!=1||idle8||!on)fault("zostal tryb 8 kolorow");norst=0;c6(69,69,69,69,69,69);a=rd(d);if(a!=6||d[2]!=69||d[4]!=4||d[5]!=1)fault("powitanie");
    // restart: teraz ma wstac sam
    hdr(0,0,0,0,101);runto(cy+24000*600);if(!restarts||!on)fault("po restarcie nie wstal");busreset();ctrl(0,5,9,0,0,0);ctrl(0,9,1,0,0,0);
    u8 o[16]={0,0,0,0,0,121,102,480>>8,480&255,320>>8,320&255};wr(o,16);if(madctl!=0x28)runto(cy+48000);
    static u16 px[153600];double tr=0,tf=0,mx=0;int n=0;
    for(int i=4;i<c;i++){char nm[300];sprintf(nm,"%s.565",v[i]);f=fopen(nm,"rb");fread(px,2,153600,f);fclose(f);sprintf(nm,"%s.rle",v[i]);
        memset(fb,0x11,sizeof fb);double t=img(nm,0,0,480,320,px,1);int b=cmp(px,0,0,480,320);if(b){printf("%s: %d zlych pikseli (kompresja)\n",v[i],b);faults++;}tf+=t;if(t>mx)mx=t;n++;
        if(i<6){memset(fb,0x11,sizeof fb);t=img(0,0,0,480,320,px,0);b=cmp(px,0,0,480,320);if(b){printf("%s: %d zlych pikseli (stary)\n",v[i],b);faults++;}tr=t;}}
    printf("pelny obraz: z kompresja srednio %.0f ms, najdluzej %.0f ms; stary sposob %.0f ms\n",tf/n,mx,tr);
    static u16 raw[153600];for(int i=0;i<153600;i++)raw[i]=rand();FILE*g=fopen("/tmp/raw.rle","wb");for(int i=0;i<153600;){u8 b[64]={0};int m=153600-i>31?31:153600-i;b[0]=m;for(int k=0;k<m;k++){b[1+2*k]=raw[i+k]>>8;b[2+2*k]=raw[i+k];}fwrite(b,1,64,g);i+=m;}{u8 e[1]={0};fwrite(e,1,1,g);}fclose(g);
    double t=img("/tmp/raw.rle",0,0,480,320,raw,1);printf("szum (najgorszy mozliwy obraz): %.0f ms, zle piksele %d\n",t,cmp(raw,0,0,480,320));
    // male prostokaty starym sposobem
    int bad=0;for(int k=0;k<200;k++){int w=1+rand()%60,h=1+rand()%30,x=rand()%(480-w),y=rand()%(320-h);for(int i=0;i<w*h;i++)px[i]=rand();img(0,x,y,w,h,px,0);bad+=cmp(px,x,y,w,h)>0;}if(bad){printf("zle prostokaty %d\n",bad);faults++;}
    // to, co zawieszalo oryginal: serie paczek po 32 B, urwany obraz, smieci
    hdr(0,0,479,319,197);for(int i=0;i<200;i++){u8 z[32]={0};wr(z,32);}runto(cy+24000*400);for(int i=0;i<100;i++)px[i]=rand();img(0,5,5,10,10,px,0);if(cmp(px,5,5,10,10)){puts("nie wstal po urwanym obrazie");faults++;}
    for(int i=0;i<300;i++){u8 z[64];for(int k=0;k<64;k++){do z[k]=rand();while(z[k]==101||z[k]==211||z[k]==121||z[k]==108);}wr(z,1+rand()%64);}runto(cy+24000*400);wr(o,16);runto(cy+48000);img(0,5,5,10,10,px,0);if(cmp(px,5,5,10,10)){puts("nie wstal po smieciach");faults++;}
    wr(o,16);runto(cy+48000);c6(0,0,0,0,0,103);runto(cy+24000*200);int nz=0;for(int j=0;j<320;j++)for(int i=0;i<480;i++)nz+=fb[j][i]!=0;if(nz){printf("czarny: %d\n",nz);faults++;}
    c6(110>>2,(110&3)<<6,0,0,0,110);runto(cy+24000);printf("podswietlenie: %d\n",S[0x9B]);
    runto(cy+24000ull*11000);printf("potwierdzona wersja %d, licznik %d\n",DF[125],DF[124]);if(DF[125]!=4||DF[124])fault("brak potwierdzenia");
    c6(7,'B','O','O',0,211);runto(cy+24000*200);printf("tryb wgrywania z programu: %s\n",boot==1?"tak":"NIE");if(boot!=1)faults++;
    printf("niebezpieczne chwile: %ld, zgubione przelaczenia: %ld\n",hazards,lost);printf("BLEDOW: %ld, stos do %02X\n",faults,0);return faults!=0;}
