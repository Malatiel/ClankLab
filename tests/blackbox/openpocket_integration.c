/* Run from a temporary build directory with a patched OpenPocket checkout:
 * cc -O2 -std=c99 -fno-builtin -I"$OPENPOCKET/engine" \
 *    "$CLANKLAB/tests/blackbox/openpocket_integration.c" \
 *    "$OPENPOCKET/engine/px_dsp.c" "$OPENPOCKET/engine/clanklab_bb.c" \
 *    "$OPENPOCKET/firmware/px_math.c" -lm -o verify && ./verify
 * The return code identifies the source line of the first failed check. */
#include "px_dsp.h"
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

int main(void)
{
    const char *names[] = {"CLANK DRY", "CLANK A", "CLANK B"};
    px_preset_t p;
    CHECK(px_preset_count() == 52 && PX_MAX_BLOCK == BLOCK);
    px_preset_factory(&p, 0);
    CHECK(same_name(p.name, "TWIN CLEAN") && p.on[PX_B_AMP] && p.on[PX_B_CAB]);
    CHECK(!p.on[PX_B_EQ] && p.p[PX_B_GATE][PX_PATCH_LEVEL] == 54);
    for(int mode = 0; mode < 3; ++mode) {
        px_preset_factory(&p, 24 + mode);
        CHECK(same_name(p.name, names[mode]) && px_order_valid(p.order));
        CHECK(same_name(px_type_name(PX_B_EQ, p.type[PX_B_EQ]), names[mode]));
        CHECK(px_nparams(PX_B_EQ, p.type[PX_B_EQ]) == 0);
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
    return 0;
}
