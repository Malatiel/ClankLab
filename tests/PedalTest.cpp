#include "../firmware/Pedal.hpp"
#include <stdio.h>

// Compare the native pedal with the full desktop processor, including a bypass
// change in both directions. The desktop suite supplies input/reference pairs.
int main(int argc, char **argv) {
    if(argc!=2) return 2;
    FILE* file=fopen(argv[1],"rb");
    if(!file) return 3;
    ClankLab::Pedal pedal;
    double maxError=0;
    for(int i=0;i<48000;++i) {
        float pair[2];
        if(fread(pair,sizeof(float),2,file)!=2) return 4;
        if(i==16384 || i==24576) pedal.Toggle();
        double actual=pedal.Process(pair[0]);
        double error=fabs(actual-pair[1]);
        if(!isfinite(error) || fabs(actual)>.89126 || error>1e-5) {
            fprintf(stderr,"Divergence at frame %d, error %.9g\n",i,error);
            return 5;
        }
        if(error>maxError) maxError=error;
    }
    if(fgetc(file)!=EOF || ferror(file)) return 6;
    fclose(file);
    printf("PASS  C++ pedal vs C# desktop, 48000 samples, maximum error %.9g\n",maxError);
    return 0;
}
