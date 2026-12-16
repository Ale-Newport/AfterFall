#include <cairo.h>
#include <png.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <vector>
#include <string>
using namespace std;
struct Box {float x,y,w,d,angle; int type,floors;};
struct Path {int type;float w;int size;float x0,y0,x1,y1;vector<float> xy;};
struct Lake {float x,y,r;};
vector<Box> boxes;
vector<Path> roads;
vector<Lake> lakes;
int W,band,sw;
double scale;
bool small;
void loadnet(const char* name){
 FILE*f=fopen(name,"rb"); if(!f)abort();
 Path p;
 while(fread(&p.type,sizeof(int),1,f)==1){
 if(fread(&p.w,4,1,f)!=1 || fread(&p.size,4,1,f)!=1 || p.size<1 || p.size>1000000)abort();
 p.xy.resize(p.size*2);
 if(fread(p.xy.data(),8,p.size,f)!=p.size)abort();
 p.x0=p.y0=1e9;p.x1=p.y1=-1e9;
 for(int i=0;i<p.size;i++){
  float x=p.xy[2*i],y=p.xy[2*i+1];
  p.x0=min(p.x0,x);p.x1=max(p.x1,x);p.y0=min(p.y0,y);p.y1=max(p.y1,y);
 }
 roads.push_back(p);
 }
 fclose(f);
}
void col(cairo_t*c,unsigned rgb,double a=1){
 cairo_set_source_rgba(c,(rgb>>16)/255.,(rgb>>8&255)/255.,(rgb&255)/255.,a);
}
void render(cairo_surface_t* dest,cairo_surface_t* ground,int left,int top){
 auto c=cairo_create(dest);
 cairo_translate(c,-left,-top);
 cairo_scale(c,scale,scale);
 cairo_save(c);cairo_scale(c,16,16);
 cairo_set_source_surface(c,ground,0,0);
 cairo_pattern_set_extend(cairo_get_source(c),CAIRO_EXTEND_PAD);
 cairo_paint(c);cairo_restore(c);
 float x0=left/scale-200,x1=(left+sw)/scale+200,y0=top/scale-200,y1=(top+band)/scale+200;
 double u=1/scale;
 auto path=[&](const Path&p){
  cairo_move_to(c,p.xy[0],p.xy[1]);for(int i=1;i<p.size;i++)cairo_line_to(c,p.xy[2*i],p.xy[2*i+1]);
 };
 auto drawroad=[&](int kind,int pass){
 for(const auto&p:roads){
 if(p.type!=kind||p.x0>x1||p.x1<x0||p.y0>y1||p.y1<y0)continue;
 path(p);
 double d=p.w, line=d;
 if(kind==0){line=max(1.45*u,d);col(c,0x508fa5);}
 if(kind==1||kind==2){line=max(1.45*u,d);col(c,pass?0xf7e4b6:0xa18967);if(!pass)line+=1.3*u;}
 if(kind==3){line=max(d>=11?1.02*u:.52*u,d);col(c,pass?0xfffdf5:0xb3afa3);if(!pass)line+=small?.30*u:1.6*u;}
 if(kind==4){line=max((d>=11?4.6:3.4)*u,d);col(c,pass?0xf4be65:0x906438);if(!pass)line+=small?2.*u:2.5*u;}
 if(kind==5){line=max(1.95*u,d);col(c,pass?0xfff6e1:0x334646);if(!pass)line+=1.45*u;}
 cairo_set_line_width(c,line);cairo_stroke(c);
 }
 };
 cairo_set_line_cap(c,CAIRO_LINE_CAP_ROUND);cairo_set_line_join(c,CAIRO_LINE_JOIN_ROUND);
 drawroad(0,0);
 for(auto l:lakes){cairo_arc(c,l.x,l.y,l.r,0,M_PI*2);col(c,0x609fb4);cairo_fill_preserve(c);col(c,0x44849a);cairo_set_line_width(c,1.2*u);cairo_stroke(c);}
 auto rect=[&](Box b){
  double a=b.angle*M_PI/180,co=cos(a),si=sin(a);
  double x=co*b.w/2,y=si*b.w/2,v=-si*b.d/2,w=co*b.d/2;
  cairo_move_to(c,b.x-x-v,b.y-y-w);cairo_line_to(c,b.x+x-v,b.y+y-w);cairo_line_to(c,b.x+x+v,b.y+y+w);cairo_line_to(c,b.x-x+v,b.y-y+w);cairo_close_path(c);
 };
 vector<const Box*> local;
 for(auto&b:boxes){
  if(b.x<x0||b.x>x1||b.y<y0||b.y>y1)continue;
  if(b.type==17){rect(b);col(c,0x91b58a);cairo_fill(c);}else local.push_back(&b);
 }
 for(int k:{1,2,3,4}){drawroad(k,0);drawroad(k,1);}
 drawroad(5,0);
 double dash[]={max(6*u,10.),max(6*u,10.)};cairo_set_line_cap(c,CAIRO_LINE_CAP_BUTT);cairo_set_dash(c,dash,2,0);drawroad(5,1);cairo_set_dash(c,nullptr,0,0);
 for(auto bp:local){
  auto b=*bp;int k=b.type;
  if(k==23)continue;
  rect(b);
  int color=0x394853;
  if(k==0||k==7||k==9||k==5||k==6)color=0x985537;
  if(k==1||k==2||k==12||k==14||k==15)color=0xb24434;
  if(k==4||k==3||k==10)color=0x626d74;
  if(k==11)color=0x132939;
  if(k>17)color=0x8c7e68;
  col(c,color);
  if(small)cairo_fill(c);
  else{cairo_fill_preserve(c);cairo_set_line_width(c,.78*u);col(c,0x382e29,.74);cairo_stroke(c);}
 }
 if(cairo_status(c)!=CAIRO_STATUS_SUCCESS){fprintf(stderr,"render error %s",cairo_status_to_string(cairo_status(c)));abort();}
 cairo_destroy(c);
}
int main(int argc,char**argv){
 if(argc!=3 || (string(argv[1])!="4096" && string(argv[1])!="16384")){
   fprintf(stderr,"Usage: draw 4096|16384 output.png\n"); return 2;
 }
 W=atoi(argv[1]);sw=min(16384,W);band=min(1024,W);small=W<10000; scale=W/65536.;
 loadnet("network");
 FILE*f=fopen("waters","rb");if(!f)abort();Lake l;while(fread(&l,sizeof(l),1,f))lakes.push_back(l);fclose(f);
 for(int i=0;i<128;i++){char name[32];snprintf(name,sizeof name,"houses%03d",i);f=fopen(name,"rb");if(!f)abort();Box b;while(fread(&b,sizeof(b),1,f))boxes.push_back(b);fclose(f);snprintf(name,sizeof name,"streets%03d",i);loadnet(name);}
 fprintf(stderr,"%zu footprints, %zu paths\n",boxes.size(),roads.size());
 auto ground=cairo_image_surface_create(CAIRO_FORMAT_RGB24,4096,4096);
 f=fopen("ground.rgb","rb");if(!f)abort();auto pix=(uint32_t*)cairo_image_surface_get_data(ground);
 for(int i=0;i<4096*4096;i++){int r=fgetc(f),g=fgetc(f),b=fgetc(f);pix[i]=r<<16|g<<8|b;}fclose(f);cairo_surface_mark_dirty(ground);
 auto png=png_create_write_struct(PNG_LIBPNG_VER_STRING,nullptr,nullptr,nullptr);
 auto info=png_create_info_struct(png);f=fopen(argv[2],"wb");if(!f)abort();png_init_io(png,f);
 png_set_IHDR(png,info,W,W,8,PNG_COLOR_TYPE_RGB,0,0,0);png_set_compression_level(png,3);
 png_set_filter(png,0,PNG_FILTER_SUB|PNG_FILTER_UP);png_write_info(png,info);
 vector<unsigned char> rgb(3L*W*band);
 for(int y=0;y<W;y+=band){
 for(int x=0;x<W;x+=sw){
 auto tile=cairo_image_surface_create(CAIRO_FORMAT_RGB24,sw,band);render(tile,ground,x,y);cairo_surface_flush(tile);
 auto px=(uint32_t*)cairo_image_surface_get_data(tile);
 for(int j=0;j<band;j++)for(int i=0;i<sw;i++){
 auto q=px[j*sw+i];auto v=&rgb[(j*W+x+i)*3];v[0]=q>>16;v[1]=q>>8;v[2]=q;
 }
 cairo_surface_destroy(tile);}
 for(int i=0;i<band;i++)png_write_row(png,&rgb[i*W*3]);
 fprintf(stderr,"%d/%d\n",y+band,W);}
 png_write_end(png,info);png_destroy_write_struct(&png,&info);fclose(f);
}
