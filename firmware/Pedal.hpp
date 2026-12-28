#pragma once

#if __STDC_HOSTED__
#include <math.h>
#else
// Freestanding object builds resolve these against libm at final link.
extern "C" double sin(double);
extern "C" double cos(double);
extern "C" double exp(double);
extern "C" double pow(double,double);
extern "C" double sqrt(double);
#endif
#include "../dsp/Steel.h"
#include "../dsp/Voice.h"
#include "FixedVoice.h"

namespace ClankLab {
// One fixed 48 kHz preset. The comparison build omits the pickup and booster.
class Pedal {
    FixedVoice voice{};
    bool enabled=true;

public:
    Pedal() {
#if CLANKLAB_CONTOUR
        voice.Init(false);
#else
        voice.Init(true);
#endif
    }

    void Toggle() { enabled=!enabled; }
    bool Enabled() const { return enabled; }

    float Process(float in) {
        return static_cast<float>(voice.Tick(in,!enabled));
    }
};
}
