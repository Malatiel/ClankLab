// Compile-only cross check. The real board entry point uses libDaisy.
#include "../firmware/Pedal.hpp"

static ClankLab::Pedal pedal;

extern "C" void ProcessBlock(const float *input, float *output, unsigned count, bool toggle) {
    if(toggle) pedal.Toggle();
    for(unsigned i=0;i<count;++i) output[i]=pedal.Process(input[i]);
}
