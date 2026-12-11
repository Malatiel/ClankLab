#include "clanklab_bb.h"

typedef struct { float b0, b1, b2, a1, a2; } Coefficients;
typedef struct { float z1, z2; } FilterState;

/* FixedVoice, Steel and Voice use RBJ sections. Each row is their normalized
 * b0,b1,b2,a1,a2 at 44100 Hz, evaluated in double and rounded to float once.
 * Repeated cascaded sections share coefficients and retain independent state. */
/* High 21 Hz, Q 0.707. */
static const Coefficients rumble = { 0.997886240f, -1.99577248f, 0.997886240f, -1.99576807f, 0.995777011f };
/* High 440 Hz, Q 0.707. */
static const Coefficients attack_low_cut = { 0.956633449f, -1.91326690f, 0.956633449f, -1.91138589f, 0.915147960f };
/* Band 2800 Hz, Q 0.85. */
static const Coefficients attack_band = { 0.185993254f, 0.0f, -0.185993254f, -1.50017571f, 0.628013492f };
/* High 1450 Hz, Q 0.707. */
static const Coefficients attack_detector = { 0.864026964f, -1.72805393f, 0.864026964f, -1.70948386f, 0.746623933f };
/* Bell 320 Hz, Q 1.4, -6 dB. */
static const Coefficients booster_body = { 0.988788903f, -1.95301735f, 0.966260016f, -1.95301735f, 0.955048919f };
/* Bell 426 Hz, Q 2, 2.5 dB. */
static const Coefficients booster_detail = { 1.00432301f, -1.97044182f, 0.969753861f, -1.97044182f, 0.974076807f };
/* Bell 685 Hz, Q 1.1, -4 dB. */
static const Coefficients booster_scoop = { 0.980509162f, -1.88535595f, 0.913861573f, -1.88535595f, 0.894370675f };
/* Shelf 5000 Hz, 6 dB. */
static const Coefficients booster_air = { 1.68825960f, -1.97675681f, 0.718033314f, -0.883596241f, 0.313132375f };
/* Bell 1500 Hz, Q 1, 3 dB. */
static const Coefficients booster_mid = { 1.03379381f, -1.79439342f, 0.802372396f, -1.79439342f, 0.836166203f };
/* Low 180 Hz, Q 1/sqrt(2). */
static const Coefficients low_split = { 0.000161487755f, 0.000322975509f, 0.000161487755f, -1.96373546f, 0.964381397f };
/* AllPass 180 Hz, Q 1/sqrt(2). */
static const Coefficients low_phase = { 0.964381397f, -1.96373546f, 1.0f, -1.96373546f, 0.964381397f };
/* Low 1500 Hz, Q 1/sqrt(2). */
static const Coefficients mid_split = { 0.00989155751f, 0.0197831150f, 0.00989155751f, -1.69960845f, 0.739174664f };
/* AllPass 1500 Hz, Q 1/sqrt(2). */
static const Coefficients mid_phase = { 0.739174664f, -1.69960845f, 1.0f, -1.69960845f, 0.739174664f };
/* Band 980 Hz, Q 0.88. */
static const Coefficients growl = { 0.0732808933f, 0.0f, -0.0732808933f, -1.83540070f, 0.853438199f };
/* Band 405 Hz, Q 0.9. */
static const Coefficients box = { 0.0310446341f, 0.0f, -0.0310446341f, -1.93468535f, 0.937910736f };
/* Band 2200 Hz, Q 1.55. */
static const Coefficients presence = { 0.0904661641f, 0.0f, -0.0904661641f, -1.73043621f, 0.819067657f };
/* Band 2800 Hz, Q 1.1. */
static const Coefficients ring = { 0.150065511f, 0.0f, -0.150065511f, -1.56638885f, 0.699868977f };
/* High 3300 Hz, Q 0.707. */
static const Coefficients click_cut = { 0.716259718f, -1.43251944f, 0.716259718f, -1.35034037f, 0.514698565f };
/* Band 5000 Hz, Q 2.3. */
static const Coefficients click_band = { 0.124415979f, 0.0f, -0.124415979f, -1.32529950f, 0.751168072f };
/* Bell 500 Hz, Q 1, -2 dB. */
static const Coefficients eq_500 = { 0.992102623f, -1.91832602f, 0.931101263f, -1.91832602f, 0.923203886f };
/* Bell 1500 Hz, Q 1, 2 dB. */
static const Coefficients eq_1500 = { 1.02235866f, -1.78572571f, 0.804938078f, -1.78572571f, 0.827296734f };
/* Bell 3000 Hz, Q 1, 2 dB. */
static const Coefficients eq_3000 = { 1.04037237f, -1.53627992f, 0.647782207f, -1.53627992f, 0.688154578f };
/* Shelf 5000 Hz, 1 dB. */
static const Coefficients eq_5000 = { 1.09128630f, -1.15556014f, 0.411704630f, -1.01100266f, 0.358433515f };

/* Exponential envelope factors use exp(-1000 / (44100 * ms)). A 37 mm pickup
 * spacing on the A string at 55 Hz and 35.5 inches gives 16.450745 samples. */
static const float attack_fast_decay = 0.985927641f;
static const float slew_9ms = 0.00251635490f;
static const float attack_slow_fall = 0.00119274796f;
static const float punch_decay = 0.999291658f;
static const float click_fast_step = 0.0297818314f;
static const float click_slow_step = 0.00226500467f;
static const float click_rise = 0.0867110342f;
static const float click_release = 0.00205930742f;
static const float input_peak_decay = 0.999622166f;
static const float limiter_decay = 0.999676108f;
static const float startup_step = 0.000647878216f;
static const float pair_fraction = 0.450744539f;
static const float output_trim = 0.0630957335f;

typedef struct {
    FilterState body, detail, scoop, air, mid;
    float history[32];
    unsigned cursor;
} PickupState;

typedef struct {
    FilterState rumble, low_cut, focus, isolate, detector;
    float fast, slow, punch;
} AttackState;

typedef struct {
    FilterState low1, low2, low_phase, match, mid1, mid2, mid_phase;
    FilterState growl, box, presence, ring;
    FilterState click_cut, click_sense, click_band;
    FilterState eq_500, eq_1500, eq_3000, eq_5000;
    float click_fast, click_slow, click_amount;
} ContourState;

typedef struct {
    PickupState pickup;
    AttackState attack;
    ContourState contour;
    float peak, fade, wet, model_mix, limit;
    unsigned started;
} Stream;

static Stream stream;

static inline float filter(const Coefficients *coef, FilterState *state, float x)
{
    float y = x * coef->b0 + state->z1;
    state->z1 = x * coef->b1 - y * coef->a1 + state->z2;
    state->z2 = x * coef->b2 - y * coef->a2;
    return y;
}

static inline float magnitude(float x) { return x < 0.0f ? -x : x; }

static float voiced_input(PickupState *state, float x)
{
    unsigned cursor = state->cursor;
    state->history[cursor] = x;
    float near_sample = state->history[(cursor - 16u) & 31u];
    float far_sample = state->history[(cursor - 17u) & 31u];
    float delayed = near_sample + pair_fraction * (far_sample - near_sample);
    state->cursor = (cursor + 1u) & 31u;

    float pair = x + 0.18f * (delayed - x);
    float contour = filter(&booster_body, &state->body, pair);
    contour = filter(&booster_detail, &state->detail, contour);
    contour = filter(&booster_scoop, &state->scoop, contour);
    contour = filter(&booster_air, &state->air, contour);
    return filter(&booster_mid, &state->mid, pair + 0.7f * (contour - pair));
}

static float track_attack(AttackState *state, float x)
{
    float clean = filter(&rumble, &state->rumble, x);
    float focused = filter(&attack_low_cut, &state->low_cut, clean);
    focused = filter(&attack_band, &state->focus, focused);
    focused = filter(&attack_band, &state->isolate, focused);
    float level = magnitude(filter(&attack_detector, &state->detector, focused));

    state->fast *= attack_fast_decay;
    if(level > state->fast) state->fast = level;
    state->slow += (state->fast - state->slow) *
                   (state->fast > state->slow ? slew_9ms : attack_slow_fall);
    float onset = 1.75f * (state->fast - 1.6f * state->slow - 0.00005f) /
                  (0.0004f + state->fast);
    state->punch *= punch_decay;
    if(onset > state->punch) state->punch = onset > 1.0f ? 1.0f : onset;
    if(state->punch < 0.002f) state->punch = 0.0f;
    return clean;
}

static float click_return(ContourState *state, float clean, float blend, float peak)
{
    float detector = filter(&click_cut, &state->click_cut, clean);
    detector = magnitude(filter(&click_band, &state->click_sense, detector));
    state->click_fast += click_fast_step * (detector - state->click_fast);
    state->click_slow += click_slow_step * (state->click_fast - state->click_slow);
    float floor = 0.000045f + 0.001f * peak;
    float target = 2.2f * (state->click_fast - 1.6f * state->click_slow - floor) /
                   (0.00017f + state->click_fast);
    if(target < 0.0f) target = 0.0f;
    if(target > 1.0f) target = 1.0f;
    state->click_amount += (target - state->click_amount) *
                           (target > state->click_amount ? click_rise : click_release);
    if(state->click_amount < 0.00001f) state->click_amount = 0.0f;
    return filter(&click_band, &state->click_band, blend) * state->click_amount * 2.375f;
}

static float contour_sample(ContourState *state, float clean, float punch, float peak)
{
    float bottom = filter(&low_split, &state->low1, clean);
    bottom = filter(&low_split, &state->low2, bottom);
    float rest = filter(&low_phase, &state->low_phase, clean) - bottom;
    float low = filter(&mid_phase, &state->match, bottom);
    float mid = filter(&mid_split, &state->mid1, rest);
    mid = filter(&mid_split, &state->mid2, mid);
    float high = filter(&mid_phase, &state->mid_phase, rest) - mid;
    float mids = 0.85f * (1.65f * filter(&growl, &state->growl, mid) -
                          0.55f * filter(&box, &state->box, mid));
    float shaped = low + mid + mids + high + 1.36f * filter(&presence, &state->presence, high);
    float ring_band = 1.25f * filter(&ring, &state->ring, high);
    float blend = shaped + 4.48f * punch * ring_band;
    float y = blend + click_return(state, clean, blend, peak);
    y = filter(&eq_500, &state->eq_500, y);
    y = filter(&eq_1500, &state->eq_1500, y);
    y = filter(&eq_3000, &state->eq_3000, y);
    return filter(&eq_5000, &state->eq_5000, y);
}

void clanklab_bb_init(void)
{
    /* Clearing through volatile bytes also works on the freestanding target,
     * where an implicit memset for large aggregate assignments is undesirable. */
    volatile unsigned char *p = (volatile unsigned char *)&stream;
    for(unsigned i = 0; i < sizeof(stream); ++i) p[i] = 0;
    stream.limit = 1.0f;
}

void clanklab_bb_process(const float *input, float *output, unsigned frames,
                         int model, int bypass)
{
    if(!frames) return;
    float target_model = model ? 1.0f : 0.0f;
    float target_wet = bypass ? 0.0f : 1.0f;
    if(!stream.started) {
        stream.model_mix = target_model;
        stream.wet = target_wet;
        stream.started = 1;
    }

    for(unsigned i = 0; i < frames; ++i) {
        /* IEEE bits keep the invalid-input check effective under fast-math. */
        union { float sample; unsigned bits; } raw;
        raw.sample = input[i];
        float x = (raw.bits & 0x7fffffffu) <= 0x41000000u ? raw.sample : 0.0f;
        stream.peak *= input_peak_decay;
        if(magnitude(x) > stream.peak) stream.peak = magnitude(x);

        stream.model_mix += (target_model - stream.model_mix) * slew_9ms;
        float voiced = voiced_input(&stream.pickup, x);
        float selected = x + stream.model_mix * (voiced - x);
        float clean = track_attack(&stream.attack, selected);
        float fx = contour_sample(&stream.contour, clean, stream.attack.punch, stream.peak);

        stream.wet += (target_wet - stream.wet) * slew_9ms;
        stream.fade += startup_step;
        if(stream.fade > 1.0f) stream.fade = 1.0f;
        float y = (x + (fx - x) * stream.wet) * output_trim * stream.fade;
        float level = magnitude(y);
        float desired = level > 0.89125f ? 0.89125f / level : 1.0f;
        stream.limit = 1.0f + (stream.limit - 1.0f) * limiter_decay;
        if(desired < stream.limit) stream.limit = desired;
        output[i] = y * stream.limit;
    }
}
