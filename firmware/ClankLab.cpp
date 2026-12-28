#include "daisy_seed.h"
#include "util/CpuLoadMeter.h"
#include "Pedal.hpp"

namespace {
daisy::DaisySeed board;
daisy::Switch footswitch;
ClankLab::Pedal pedal;
daisy::CpuLoadMeter meter;
// Read these fractions of the 1 ms audio deadline over SWD, without logging in the ISR.
volatile float averageLoad, peakLoad;

void Audio(daisy::AudioHandle::InputBuffer in, daisy::AudioHandle::OutputBuffer out,
           size_t frames) {
    meter.OnBlockStart();
    footswitch.Debounce();
    if(footswitch.RisingEdge()) {
        pedal.Toggle();
        board.SetLed(pedal.Enabled());
    }
    for(size_t i=0;i<frames;++i) {
        float sample=pedal.Process(in[0][i]);
        out[0][i]=sample;
        out[1][i]=sample;
    }
    meter.OnBlockEnd();
    averageLoad=meter.GetAvgCpuLoad();
    peakLoad=meter.GetMaxCpuLoad();
}
}

int main() {
    board.Init();
    board.SetAudioSampleRate(daisy::SaiHandle::Config::SampleRate::SAI_48KHZ);
    board.SetAudioBlockSize(48);
    meter.Init(48000,48);
    footswitch.Init(daisy::DaisySeed::GetPin(0));
    board.SetLed(pedal.Enabled());
    board.StartAudio(Audio);
    for(;;) {}
}
