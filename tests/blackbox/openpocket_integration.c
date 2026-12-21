/* Run from a temporary build directory with a patched OpenPocket checkout:
 * cc -O2 -std=c99 -fno-builtin -I"$OPENPOCKET/engine" \
 *    "$CLANKLAB/tests/blackbox/openpocket_integration.c" \
 *    "$OPENPOCKET/engine/px_dsp.c" "$OPENPOCKET/engine/clanklab_bb.c" \
 *    "$OPENPOCKET/firmware/px_math.c" -lm -o verify && ./verify
 * The return code identifies the source line of the first failed check. */
#include "px_dsp.h"
#include "clanklab_bb.h"
#include <math.h>

#define CHECK(condition) do { if(!(condition)) return __LINE__; } while(0)

enum { BLOCK = 64, WARM = 8192, N = 8192, ONSET = 4096 };
static px_engine engine;
static float samples[N], dry[N], off[N], contour[N], voice[N];

static int same_name(const char *a, const char *b)
{
    while(*a && *a == *b) { ++a; ++b; }
    return *a == *b;
}

static int render(int slot, int eq_disabled, float *result)
{
    float zero[BLOCK] = {0}, tail[BLOCK];
    px_preset_t p;
    px_preset_factory(&p, slot);
    if(eq_disabled) p.on[PX_B_EQ] = 0;
    px_engine_init(&engine, PX_SR);
    px_engine_set(&engine, &p);
    for(int n = 0; n < WARM; n += BLOCK)
        px_engine_process(&engine, zero, tail, BLOCK);
    /* OpenPocket maintains an alternating anti-denormal signal at ~1e-15. */
    for(int k = 0; k < BLOCK; ++k)
        if(!(fabsf(tail[k]) < 1e-9f)) return 0;
    for(int n = 0; n < N; n += BLOCK)
        px_engine_process(&engine, samples + n, result + n, BLOCK);
    for(int k = 0; k < N; ++k)
        if(!(fabsf(result[k]) < 1.21f)) return 0;
    return 1;
}

static double attack_power(const float *signal)
{
    double re = 0, im = 0;
    for(int i = 0; i < 441; ++i) {
        float angle = 6.28318530718f * 5000.0f * i / PX_SR;
        float window = 1.0f - cosf(6.28318530718f * i / 441.0f);
        float sample = signal[ONSET + i] * window;
        re += sample * cosf(angle);
        im -= sample * sinf(angle);
    }
    return re * re + im * im;
}

/* A single-frame probe exposes the EQ input and output via the two DC
 * filters. Compare the selected slot with an independent call to the DSP,
 * without duplicating OpenPocket's filters or its final soft limiter. */
static int matches_model(int slot, int model, int bypass)
{
    static float input[N], output[N];
    px_preset_t p;
    px_preset_factory(&p, slot);
    px_engine_init(&engine, PX_SR);
    px_engine_set(&engine, &p);
    for(int k = 0; k < N; ++k) {
        float sample;
        px_engine_process(&engine, samples + k, &sample, 1);
        input[k] = engine.dc_y1 + engine.dn;
        output[k] = engine.odc_x1;
    }
    clanklab_bb_init();
    clanklab_bb_process(input, input, N, model, bypass);
    for(int k = 0; k < N; ++k)
        if(!(fabsf(output[k] - 15.8489319f * input[k]) < 3e-6f)) return 0;
    return 1;
}

int main(void)
{
    const char *names[] = {"CLANK DRY", "CLANK A", "CLANK B", "STEEL PEDAL",
                           "PUNCH DI", "PUNCH CLEAN", "BROKEN MID"};
    const char *eq_names[] = {"5 BAND", "GRAPHIC 5", "PARAMETRIC"};
    const int models[] = {0, 0, 1, 2, 3, 4, 5};
    px_preset_t p;
    CHECK(px_preset_count() == 52 && PX_MAX_BLOCK == BLOCK);
    CHECK(sizeof(p) == 110 && PX_NPAR == 5 && PX_CLANK_FIRST == 24);
    CHECK(px_ntypes(PX_B_EQ) == 10);
    for(int t = 0; t < 3; ++t) {
        CHECK(same_name(px_type_name(PX_B_EQ, t), eq_names[t]));
        CHECK(px_nparams(PX_B_EQ, t) == 5);
    }
    px_preset_factory(&p, 0);
    CHECK(same_name(p.name, "TWIN CLEAN") && p.on[PX_B_AMP] && p.on[PX_B_CAB]);
    CHECK(!p.on[PX_B_EQ] && p.p[PX_B_GATE][PX_PATCH_LEVEL] == 54);
    px_preset_factory(&p, 23);
    CHECK(same_name(p.name, "ACOUSTIC") && !p.on[PX_B_EQ]);
    for(int slot = 31; slot < 52; ++slot) {
        char user[] = "USER 00";
        user[5] = (char)('0' + (slot + 1) / 10);
        user[6] = (char)('0' + (slot + 1) % 10);
        px_preset_factory(&p, slot);
        CHECK(same_name(p.name, user) && !p.on[PX_B_EQ]);
        CHECK(p.on[PX_B_AMP] && p.on[PX_B_CAB] && p.on[PX_B_REVERB]);
    }
    for(int mode = 0; mode < 7; ++mode) {
        px_preset_factory(&p, 24 + mode);
        CHECK(same_name(p.name, names[mode]) && px_order_valid(p.order));
        CHECK(p.type[PX_B_EQ] == 3 + mode);
        CHECK(same_name(px_type_name(PX_B_EQ, p.type[PX_B_EQ]), names[mode]));
        CHECK(px_nparams(PX_B_EQ, p.type[PX_B_EQ]) == 0);
        CHECK(same_name(px_param_name(PX_B_EQ, p.type[PX_B_EQ], 0), ""));
        for(int k = 0; k < PX_NPAR; ++k) CHECK(p.p[PX_B_EQ][k] == 50);
        CHECK(p.p[PX_B_GATE][PX_PATCH_LEVEL] == 50);
        for(int block = 0; block < PX_NBLK; ++block)
            CHECK(p.on[block] == (block == PX_B_EQ));
    }
    for(int k = 0; k < N; ++k) {
        float phase = 6.28318530718f * k / PX_SR;
        samples[k] = .12f * sinf(100.0f * phase);
        if(k >= ONSET) {
            float t = (k - ONSET) / PX_SR;
            float env = t < .002f ? t * 500.0f : 1.0f;
            samples[k] += .006324555f * env * sinf(6.28318530718f * 5000.0f * t);
        }
    }
    CHECK(render(24, 1, off));
    CHECK(render(24, 0, dry));
    CHECK(render(25, 0, contour));
    CHECK(render(26, 0, voice));
    for(int k = 0; k < N; ++k)
        CHECK(fabsf(dry[k] - off[k]) < 3e-6f);
    double dry_power = attack_power(dry), a_power = attack_power(contour);
    double b_power = attack_power(voice);
    CHECK(dry_power > .001 && a_power > 4 * dry_power);
    /* Windows and the isolated C kernel give +1.67 dB for this B/A attack.
     * Permit 1..2.5 dB for the common DC filter and the engine's mix. */
    CHECK(b_power > 1.2589 * a_power && b_power < 1.7783 * a_power);
    for(int mode = 0; mode < 7; ++mode) {
        CHECK(matches_model(24 + mode, models[mode], mode == 0));
        CHECK(render(24 + mode, 1, contour));
        for(int k = 0; k < N; ++k) CHECK(fabsf(contour[k] - off[k]) < 3e-6f);
        if(mode >= 3) {
            CHECK(render(24 + mode, 0, contour));
            double power = 0, difference = 0;
            for(int k = 0; k < N; ++k) {
                double d = contour[k] - dry[k];
                power += contour[k] * contour[k];
                difference += d * d;
            }
            CHECK(power > .001 && difference > .001);
        }
    }
    /* Switch without resetting the engine, then restore the stock EQs. */
    px_engine_init(&engine, PX_SR);
    for(int i = 0; i < 10; ++i) {
        if(i < 7) px_preset_factory(&p, 24 + i);
        else p.type[PX_B_EQ] = (uint8_t)(i - 7);
        CHECK(px_engine_change(&engine, &p) == PX_CH_FULL);
        px_engine_set(&engine, &p);
        CHECK(px_engine_change(&engine, &p) == PX_CH_NONE);
        CHECK(engine.eq_n == (i < 7 ? 0 : i == 9 ? 3 : 5));
        for(int k = 0; k < 16 * BLOCK; k += BLOCK)
            px_engine_process(&engine, samples + ONSET + k, contour + k, BLOCK);
        for(int k = 0; k < 16 * BLOCK; ++k) CHECK(fabsf(contour[k]) < 1.21f);
        p.on[PX_B_EQ] = 0;
        CHECK(px_engine_change(&engine, &p) == PX_CH_KNOBS);
        p.on[PX_B_EQ] = 1;
    }
    return 0;
}
