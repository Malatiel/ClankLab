/* Standalone C99 test. Add -Ifirmware/blackbox and link with clanklab_bb.c.
 * The exit code is the line of the first failed check. */
#include "clanklab_bb.h"
#include <limits.h>
#include <stdint.h>

#define CHECK(condition) do { if(!(condition)) return __LINE__; } while(0)
enum { DRY = 6, N = 8192, PROBE = 128, HISTORY = 660 };
static float input[N + PROBE], output[N + PROBE], reference[N + PROBE];
static float poison[HISTORY], silence[N];

/* Check IEEE bits so fast-math cannot assume that NaN and infinity are absent. */
typedef union { float sample; uint32_t bits; } Word;

static float magnitude(float x)
{
    Word w;
    w.sample = x;
    w.bits &= 0x7fffffffu;
    return w.sample;
}

static int bounded(float x)
{
    Word w;
    w.sample = magnitude(x);
    return w.bits < 0x7f800000u && w.sample <= 0.891251f;
}

static uint32_t random_word(void)
{
    static uint32_t seed = 1931;
    seed = seed * 1664525u + 1013904223u;
    return seed;
}

static void render(int route, const float *in, float *out, unsigned count)
{
    clanklab_bb_process(in, out, count, route == DRY ? 0 : route, route == DRY);
}

int main(void)
{
    static const uint32_t invalid[] = {
        0x7fc00001u, 0x7f800000u, 0xff800000u, 0x41000001u, 0xc1000001u
    };
    static const int unknown[] = { -1, 6, INT_MIN, INT_MAX };
    const float trim = 0.0630957335f;
    for(int i = 80; i < N; ++i)
        input[i] = ((int)(random_word() >> 16) - 32768) / 131072.0f;
    /* Avoid saturating the main accent while old prefixes could still be read. */
    for(int i = 80; i < 132; ++i) input[i] *= 1.0f / 128;
    for(unsigned i = 0; i < sizeof(invalid)/sizeof(invalid[0]); ++i)
        input[107 + 997*i] = 0.0f;

    /* A new note after 80 quiet samples must not see the preceding run's
     * energy in the 12 ms reference window. Compare silent and loud history. */
    poison[270] = 0.02f;
    for(int route = DRY; route >= 0; --route) {
        clanklab_bb_init();
        render(5, silence, output, HISTORY);
        clanklab_bb_init();
        render(route, input, reference, N);
        clanklab_bb_init();
        render(5, poison, output, HISTORY);
        clanklab_bb_init();
        clanklab_bb_process(0, 0, 0, 1, 1);
        for(int i = 0; i < N; ++i) output[i] = input[i];
        output[N] = 3.0f;
        for(unsigned offset = 0; offset < N;) {
            unsigned count = 1 + random_word() % 63;
            if(count > N - offset) count = N - offset;
            clanklab_bb_process(0, 0, 0, 2, !route);
            render(route, output + offset, output + offset, count);
            offset += count;
        }
        CHECK(output[N] == 3.0f);
        for(int i = 0; i < N; ++i) {
            CHECK(bounded(output[i]) && bounded(reference[i]));
            CHECK(output[i] == reference[i]);
            if(route == DRY && i >= 1600)
                CHECK(magnitude(output[i] - input[i]*trim) < 1e-7f);
        }

        /* Rejected samples must behave like zeros, including all later state. */
        for(int i = 0; i < N; ++i) output[i] = input[i];
        for(unsigned i = 0; i < sizeof(invalid)/sizeof(invalid[0]); ++i) {
            Word w;
            w.bits = invalid[i];
            output[107 + 997*i] = w.sample;
        }
        clanklab_bb_init();
        render(route, output, output, N);
        for(int i = 0; i < N; ++i) CHECK(bounded(output[i]) && output[i] == reference[i]);
    }

    /* The final reference above is Contour. */
    for(unsigned k = 0; k < sizeof(unknown)/sizeof(unknown[0]); ++k) {
        clanklab_bb_init();
        clanklab_bb_process(input, output, N, unknown[k], 0);
        for(int i = 0; i < N; ++i) CHECK(output[i] == reference[i]);
    }

    /* On steady DC, a hard wet/dry switch would jump by about 0.008.
     * Then probe that every ordered pair actually reaches the new sound. */
    for(int i = 0; i < N; ++i) input[i] = 0.125f;
    for(int i = N; i < N + PROBE; ++i)
        input[i] = ((int)(random_word() >> 16) - 32768) / 131072.0f;
    for(int to = 0; to <= DRY; ++to) {
        clanklab_bb_init();
        render(to, input, reference, N + PROBE);
        for(int from = 0; from <= DRY; ++from) {
            clanklab_bb_init();
            render(from, input, output, N);
            float previous = output[N-1];
            render(to, input, output, N + PROBE);
            for(int i = 0; i < N; ++i) {
                CHECK(bounded(output[i]) && magnitude(output[i] - previous) < 0.0004f);
                previous = output[i];
            }
            for(int i = N; i < N + PROBE; ++i)
                CHECK(bounded(output[i]) && magnitude(output[i] - reference[i]) < 1e-5f);
        }
    }

    /* Drive the limiter at the accepted input boundaries and check recovery. */
    int limited = 0;
    for(int i = 0; i < N; ++i)
        input[i] = i < 2048 ? 0.0f : ((i / 7) & 1) ? 8.0f : -8.0f;
    for(int route = 0; route <= DRY; ++route) {
        clanklab_bb_init();
        render(route, input, output, N);
        for(int i = 0; i < N; ++i) {
            CHECK(bounded(output[i]));
            if(magnitude(output[i]) > 0.89124f) limited = 1;
        }
        render(route, silence, output, N);
        for(int i = 0; i < N; ++i) CHECK(bounded(output[i]));
        for(int i = N - 256; i < N; ++i) CHECK(magnitude(output[i]) < 1e-5f);
    }
    CHECK(limited);
    return 0;
}
