#include "clanklab_bb.h"

/* Fixed selections from Tone.Factory at 44100 Hz. All coefficient calculations
 * are performed offline in double precision and rounded to float once.
 * Two-integrator sections match OutputStage.Section: A=10^(dB/40),
 * g=tan(pi*Hz/Fs), k=1/(Q*A), a1=1/(1+g*(g+k)), a2=g*a1, a3=g*a2.
 * For a bell the last coefficient is (A*A-1)*k, otherwise it is k.
 * Keeping both integrators avoids DC gain errors at 21, 65 and 125 Hz. */
typedef struct { float a1, a2, a3, mix; } Section;
typedef struct { float b0, b1, b2, a1, a2; } Biquad;
typedef struct { float z1, z2; } State;

static const Section rumble = { 0.99788624f, 0.00149283546f, 0.00000223327834f, 1.41442716f };
static const Section low_split = { 0.9820292f, 0.0125930812f, 0.000161487755f, 1.41421354f };
static const Section mid_split = { 0.859695792f, 0.0922156721f, 0.00989155751f, 1.41421354f };

/* Other RBJ sections, ordered b0, b1, b2, a1, a2. */
static const Biquad attack_low_cut = { 0.956633449f, -1.9132669f, 0.956633449f, -1.91138589f, 0.91514796f };
static const Biquad attack_detector = { 0.864026964f, -1.72805393f, 0.864026964f, -1.70948386f, 0.746623933f };
static const Biquad click_cut = { 0.716259718f, -1.43251944f, 0.716259718f, -1.35034037f, 0.514698565f };
static const Biquad growl = { 0.0732808933f, 0.0f, -0.0732808933f, -1.8354007f, 0.853438199f };
static const Biquad box = { 0.0310446341f, 0.0f, -0.0310446341f, -1.93468535f, 0.937910736f };
static const Biquad presence = { 0.0904661641f, 0.0f, -0.0904661641f, -1.73043621f, 0.819067657f };
static const Biquad booster_air = { 1.6882596f, -1.97675681f, 0.718033314f, -0.883596241f, 0.313132375f };
static const Biquad contour_air = { 1.0912863f, -1.15556014f, 0.41170463f, -1.01100266f, 0.358433515f };
static const Biquad drop_low_pass = { 0.0831598714f, 0.166319743f, 0.0831598714f, -1.03517115f, 0.367810696f };
static const Biquad repeat_band[] = {
    { 0.052169174f, 0.0f, -0.052169174f, -1.85807538f, 0.895661652f }, /* 1400 Hz */
    { 0.0883088335f, 0.0f, -0.0883088335f, -1.70893288f, 0.823382318f }, /* 2500 Hz */
    { 0.142471358f, 0.0f, -0.142471358f, -1.37447023f, 0.715057254f }  /* 4500 Hz */
};

static const Section booster[] = {
    { 0.977016568f, 0.0222760625f, 0.000507896126f, -0.503279805f }, /* 320 Hz, -6 dB */
    { 0.986129642f, 0.0299356207f, 0.000908745977f, 0.144408837f }, /* 426 Hz, +2.5 dB */
    { 0.944931626f, 0.0461473912f, 0.00225368864f, -0.422361076f }, /* 685 Hz, -4 dB */
};
static const Section contour_eq[] = {
    { 0.960382462f, 0.0342223011f, 0.00121947879f, -0.230767518f }, /* 500 Hz, -2 dB */
    { 0.903255582f, 0.0968881398f, 0.0103927515f, 0.230767518f }, /* 1500 Hz, +2 dB */
    { 0.806108594f, 0.174948171f, 0.0379686579f, 0.230767518f }, /* 3000 Hz, +2 dB */
};
static const Section steel_eq[] = {
    { 0.978965878f, 0.0174367186f, 0.000310571748f, -0.347107083f }, /* 250 Hz, -3 dB */
    { 0.903255582f, 0.0968881398f, 0.0103927515f, 0.230767518f }, /* 1500 Hz, +2 dB */
    { 0.996865928f, 0.00461598625f, 0.0000213743169f, 0.082280606f }, /* 65 Hz, +1 dB */
    { 0.9710356f, 0.0346019156f, 0.0012330059f, -0.164833933f }, /* 500 Hz, -2 dB */
    { 0.949477077f, 0.0677534342f, 0.00483479537f, 0.082280606f }, /* 1000 Hz, +1 dB */
    { 0.899363637f, 0.12901175f, 0.0185064524f, 0.164833933f }, /* 2000 Hz, +2 dB */
    { 0.832481802f, 0.211975917f, 0.0539756976f, 0.416876584f }, /* 3500 Hz, +5 dB */
    { 0.734196126f, 0.273164183f, 0.101633146f, 0.247933626f }, /* 5000 Hz, +3 dB */
};
static const Section punch_eq[] = {
    { 0.997203469f, 0.00461754901f, 0.0000213815547f, 0.247933626f }, /* 65 Hz, +3 dB */
    { 0.99459815f, 0.00885687303f, 0.0000788702455f, 0.247933626f }, /* 125 Hz, +3 dB */
    { 0.979930162f, 0.017453894f, 0.000310877687f, -0.681382775f }, /* 250 Hz, -8 dB */
    { 0.967760921f, 0.0344852284f, 0.00122884777f, -0.331855118f }, /* 500 Hz, -4 dB */
    { 0.962317705f, 0.0686697215f, 0.00490018073f, 0.591351271f }, /* 1000 Hz, +7 dB */
    { 0.869890332f, 0.124783859f, 0.0178999715f, -0.331855118f }, /* 2000 Hz, -4 dB */
    { 0.808706582f, 0.205922008f, 0.0524341837f, 0.082280606f }, /* 3500 Hz, +1 dB */
    { 0.678888857f, 0.252586603f, 0.0939770862f, -0.331855118f }, /* 5000 Hz, -4 dB */
};
static const Section broken_eq[] = {
    { 0.974942267f, 0.0173650533f, 0.000309295283f, -1.06719649f }, /* 250 Hz, -12 dB */
    { 0.967760921f, 0.0344852284f, 0.00122884777f, -0.331855118f }, /* 500 Hz, -4 dB */
    { 0.96045202f, 0.0685365871f, 0.00489068078f, 0.503279805f }, /* 1000 Hz, +6 dB */
    { 0.864144742f, 0.123959675f, 0.0177817438f, -0.416876584f }, /* 2000 Hz, -5 dB */
    { 0.788078427f, 0.200669423f, 0.051096715f, -0.164833933f }, /* 3500 Hz, -2 dB */
    { 0.669873357f, 0.249232307f, 0.0927290842f, -0.416876584f }, /* 5000 Hz, -5 dB */
};

/* The four upper-band drive substeps use AttackPath's two Sallen-Key
 * sections with g=1/(2*176400*sqrt(R1*R2*Cf*Cg)). */
static const Section drive_lp1 = { 0.690223873f, 0.131901607f, 0.025206361f, 2.15743947f };
static const Section drive_lp2 = { 0.917845607f, 0.0545468219f, 0.00324167358f, 1.44669664f };
static const Biquad drive_upper = { 0.904139757f, -1.80827951f, 0.904139757f, -1.79907167f, 0.817487359f };

enum { CONTOUR, PAIR, STEEL, PUNCH_DI, PUNCH_CLEAN, BROKEN_MID };
typedef struct {
    Biquad focus, ring, click;
    float decay;
} AttackSetting;

static const AttackSetting attacks[] = {
    { /* Clank 2800 Hz, click 5000 Hz, decay 32 ms */
        { 0.185993254f, 0.0f, -0.185993254f, -1.50017571f, 0.628013492f },
        { 0.150065511f, 0.0f, -0.150065511f, -1.56638885f, 0.699868977f },
        { 0.124415979f, 0.0f, -0.124415979f, -1.3252995f, 0.751168072f }, 0.999291658f
    },
    { /* Clank 2800 Hz, click 4900 Hz, decay 25 ms */
        { 0.185993254f, 0.0f, -0.185993254f, -1.50017571f, 0.628013492f },
        { 0.150065511f, 0.0f, -0.150065511f, -1.56638885f, 0.699868977f },
        { 0.122604169f, 0.0f, -0.122604169f, -1.34424841f, 0.754791677f }, 0.999093354f
    },
    { /* Clank 3350 Hz, click 4000 Hz, decay 26 ms */
        { 0.21273604f, 0.0f, -0.21273604f, -1.39856052f, 0.574527919f },
        { 0.172738701f, 0.0f, -0.172738701f, -1.4696151f, 0.654522598f },
        { 0.104980141f, 0.0f, -0.104980141f, -1.50712943f, 0.790039718f }, 0.999128222f
    },
};

typedef struct {
    Section mid;
    float character, weight, bass, growl, brightness, clank, click;
} Voicing;

/* Contour and Pair share the legacy path. The pickup and booster mix is
 * zero on Contour. Both Punch presets share one voicing before the drive. */
static const Voicing voicings[] = {
    { { 0.907639921f, 0.0973584205f, 0.0104431966f, 0.347107083f }, 0.70f, 0.180f, 1.0f, 0.85f, 1.360f, 4.48f, 2.375f },
    { { 0.93248266f, 0.0698799193f, 0.00523677561f, 0.230767518f }, 0.60f, 0.180f, 1.0f, 0.68f, 1.120f, 4.80f, 2.450f },
    { { 0.898657501f, 0.0963949189f, 0.0103398459f, 0.115192845f }, 0.50f, 0.135f, 1.0f, 0.18f, 1.088f, 4.80f, 2.500f },
    { { 0.907639921f, 0.0973584205f, 0.0104431966f, 0.347107083f }, 0.50f, 0.135f, 1.12201846f, 0.25f, 1.088f, 4.80f, 2.500f }
};

/* 1.5 ms per window. Eight reference windows, one dip and one rise. */
enum { WINDOW = 66, HISTORY = 10 * WINDOW, HOLD = 1764 };
typedef struct {
    State rumble, low_cut, focus, isolate, detector;
    float fast, slow, punch;
} AttackState;
typedef struct {
    State band;
    float sum, last_cycle;
} RepeatBand;
typedef struct {
    RepeatBand bands[3];
    unsigned cursor, primed, hold;
    float rise, punch;
} Reattack;
typedef struct {
    State first, second, upper;
    float previous, treble, low_cut, grunt, coupling;
} DriveState;
typedef struct {
    State booster[3], air, mid;
    float history[64];
    unsigned cursor;
} PickupState;
typedef struct {
    State low1, low2, match, mid1, mid2, growl, box, presence, ring;
    State click_cut, click_sense, click_band;
    float click_fast, click_slow, click_amount;
} ContourState;
typedef struct {
    PickupState pickup;
    AttackState advance, attack;
    ContourState contour;
    Reattack repeat;
    DriveState drive;
    State eq[8], top;
    float depth, compression, peak, fade, wet, model_mix, limit, transition;
    int model, started;
} Stream;

static Stream stream;
/* Prefix data is read only after it has been overwritten since reset. */
static float history[3][HISTORY];

static inline float magnitude(float x) { return x < 0.0f ? -x : x; }
static inline float maximum(float a, float b) { return a > b ? a : b; }
static inline float minimum(float a, float b) { return a < b ? a : b; }

/* Positive normal arguments >= 1. Two Newton steps after the exponent
 * estimate give relative error below 5e-6 without a runtime math library. */
static inline float inverse_root(float x)
{
    union { float value; unsigned bits; } seed;
    seed.value = x;
    seed.bits = 0x5f375a86u - (seed.bits >> 1);
    float y = seed.value;
    y *= 1.5f - 0.5f*x*y*y;
    y *= 1.5f - 0.5f*x*y*y;
    return y;
}

static inline float filter(const Biquad *c, State *s, float x)
{
    float y = x*c->b0 + s->z1;
    s->z1 = x*c->b1 - y*c->a1 + s->z2;
    s->z2 = x*c->b2 - y*c->a2;
    return y;
}

static inline float section(const Section *c, State *s, float x, float *band)
{
    float v = x - s->z2;
    float b = c->a1*s->z1 + c->a2*v;
    float low = s->z2 + c->a2*s->z1 + c->a3*v;
    s->z1 = 2.0f*b - s->z1;
    s->z2 = 2.0f*low - s->z2;
    *band = b;
    return low;
}

static inline float bell(const Section *c, State *s, float x)
{
    float band;
    section(c, s, x, &band);
    return x + c->mix*band;
}

/* The first low-pass also gives the matched all-pass x-2*k*band. */
static inline float split(const Section *c, State *a, State *b, float x, float *low)
{
    float band, unused;
    float first = section(c, a, x, &band);
    *low = section(c, b, first, &unused);
    return x - 2.0f*c->mix*band - *low;
}

static float track_attack(AttackState *s, const AttackSetting *c, float x)
{
    float band;
    float low = section(&rumble, &s->rumble, x, &band);
    float clean = x - low - rumble.mix*band;
    float y = filter(&attack_low_cut, &s->low_cut, clean);
    y = filter(&c->focus, &s->focus, y);
    y = filter(&c->focus, &s->isolate, y);
    float level = magnitude(filter(&attack_detector, &s->detector, y));
    s->fast = maximum(level, s->fast*0.985927641f);
    s->slow += (s->fast - s->slow)*(s->fast > s->slow ? 0.0025163549f : 0.00119274796f);
    float rise = 1.75f*(s->fast - 1.6f*s->slow - 0.00005f);
    s->punch *= c->decay;
    if(rise > 0.0f) s->punch = maximum(s->punch, minimum(1.0f, rise/(0.0004f + s->fast)));
    if(s->punch < 0.002f) s->punch = 0.0f;
    return clean;
}

static float voiced_input(PickupState *s, const Voicing *v, float x, int drop, float depth)
{
    /* 37 mm spacing, 35.5 inches at 55 Hz or 37 inches at 27.5 Hz. */
    unsigned cursor = s->cursor;
    unsigned tap = cursor - (drop ? 31u : 16u);
    s->history[cursor] = x;
    float a = s->history[tap & 63u], b = s->history[(tap - 1u) & 63u];
    float delayed = a + (drop ? 0.567644954f : 0.450744539f)*(b-a);
    s->cursor = (cursor+1u) & 63u;

    float pair = x + v->weight*(1.0f - 0.5f*depth)*(delayed-x);
    float y = bell(&booster[0], &s->booster[0], pair);
    y = bell(&booster[1], &s->booster[1], y);
    y = bell(&booster[2], &s->booster[2], y);
    y = filter(&booster_air, &s->air, y);
    return bell(&v->mid, &s->mid, pair + v->character*(y-pair));
}

static float compress(float x, int drop)
{
    float level = magnitude(x);
    stream.compression += (level-stream.compression)*
                          (level > stream.compression ? 0.0016183845f : 0.000215936088f);
    /* 4:1 above -18 dBFS (Drop A) or -21 dBFS (Steel).
     * r^(-3/4) = 1/sqrt(r) * 1/sqrt(sqrt(r)). */
    float r = stream.compression*(drop ? 7.94328213f : 11.2201843f);
    if(r <= 1.0f) return x;
    float root = inverse_root(r);
    float compressed = x*root*inverse_root(r*root);
    return drop ? compressed : x + 0.2f*(compressed-x);
}

/* Rebase the rolling sums once per revolution, as in ReattackDetector.
 * The current slot still holds the prefix from one revolution ago. */
static inline float prefix(const float *data, int index, float last, unsigned primed)
{
    if(index >= 0) return last + data[index];
    return primed ? data[HISTORY+index] : 0.0f;
}

static float band_rise(Reattack *s, int i, float high, float floor)
{
    RepeatBand *b = &s->bands[i];
    int n = (int)s->cursor;
    if(!n) {
        b->last_cycle = b->sum;
        b->sum = 0.0f;
    }
    float v = filter(&repeat_band[i], &b->band, high);
    b->sum += v*v;
    float *data = history[i];
    float end = b->last_cycle + b->sum;
    float middle = prefix(data, n-WINDOW, b->last_cycle, s->primed);
    float start = prefix(data, n-2*WINDOW, b->last_cycle, s->primed);
    float reference = (start - (s->primed ? data[n] : 0.0f))*0.125f;
    data[n] = b->sum;
    float baseline = maximum(floor + maximum(0.0f, middle-start), 0.0015f*reference);
    float rise = minimum(end-middle, reference);
    if(rise <= 18.0f*baseline) return 0.0f;
    if(rise >= 28.0f*baseline) return 1.0f;
    return 0.1f*(rise/baseline - 18.0f);
}

static float reattack(Reattack *s, float high, float peak, float decay)
{
    float noise = 0.000012f + 0.00004f*peak;
    float floor = noise*noise*WINDOW;
    float a = band_rise(s, 0, high, floor);
    float b = band_rise(s, 1, high, floor);
    float c = band_rise(s, 2, high, floor);
    float rise = maximum(minimum(a,b), minimum(maximum(a,b),c));
    if(++s->cursor == HISTORY) {
        s->cursor = 0;
        s->primed = 1;
    }
    if(rise > 0.0f) {
        if(!s->hold || s->rise > 0.0f) s->rise = rise;
        s->hold = HOLD;
    } else {
        s->rise = 0.0f;
        if(s->hold) --s->hold;
    }
    if(s->rise > s->punch) s->punch += 0.0867110342f*(s->rise-s->punch);
    else s->punch *= decay;
    if(s->punch < 0.002f) s->punch = 0.0f;
    return s->punch;
}

static float click_return(ContourState *s, const Biquad *band, float clean, float blend,
                          float peak, int adaptive)
{
    float detector = filter(&click_cut, &s->click_cut, clean);
    detector = magnitude(filter(band, &s->click_sense, detector));
    s->click_fast += 0.0297818314f*(detector-s->click_fast);
    s->click_slow += 0.00226500467f*(s->click_fast-s->click_slow);
    float floor = 0.000045f + 0.001f*peak;
    float rise = 2.2f*(s->click_fast - 1.6f*s->click_slow - floor);
    float target = adaptive ? stream.repeat.rise : 0.0f;
    if(rise > 0.0f) target = maximum(target, minimum(1.0f, rise/(0.00017f+s->click_fast)));
    float threshold = 0.0004f + 0.05f*peak;
    if(adaptive && s->click_fast > threshold) target *= threshold/s->click_fast;
    s->click_amount += (target - s->click_amount)*
                       (target > s->click_amount ? 0.0867110342f : 0.00205930742f);
    if(s->click_amount < 0.00001f) s->click_amount = 0.0f;
    return filter(band, &s->click_band, blend)*s->click_amount;
}

static inline float one_pole(float *state, float coefficient, float x)
{
    float step = coefficient*(x - *state);
    float low = *state + step;
    *state = low + step;
    return low;
}

static float drive_return(DriveState *s, float x, float peak, float emphasis, int broken)
{
    /* Punch Clean 28%, Broken Mid 46%. Precompute 3+75*d^3 and .91*d^2.
     * Only mid + high feed this 4x path. Grunt Boost is a 450 Hz low shelf. */
    float step = (x - s->previous)*0.25f;
    float level = minimum(1.0f, peak);
    float gain = (broken ? 10.3002005f : 4.64639997f)/(0.025f+level);
    float mix = (broken ? 0.192555994f : 0.0713440031f)*level*(1.0f+0.5f*emphasis);
    float y = 0.0f;
    for(int i=1; i<=4; ++i) {
        float v = s->previous + i*step;
        v += 1.45268548f*(v - one_pole(&s->treble, 0.0639484003f, v));
        v -= one_pole(&s->low_cut, 0.000640730548f, v);
        if(broken) v += one_pole(&s->grunt, 0.00795071758f, v);
        float u = v*gain;
        float sat = u*inverse_root(1.0f+u*u);
        float clipped = sat*(1.0f+0.045f*sat);
        float driven = mix*(clipped - one_pole(&s->coupling, 0.00531445025f, clipped));
        float unused;
        float first = section(&drive_lp1, &s->first, driven, &unused);
        y = section(&drive_lp2, &s->second, first, &unused);
    }
    s->previous = x;
    return filter(&drive_upper, &s->upper, y);
}

static float output_eq(float y, int model)
{
    const Section *bands;
    unsigned count;
    if(model <= PAIR) {
        bands = contour_eq;
        count = sizeof(contour_eq)/sizeof(contour_eq[0]);
    } else if(model == STEEL) {
        bands = steel_eq;
        count = sizeof(steel_eq)/sizeof(steel_eq[0]);
    } else if(model == BROKEN_MID) {
        bands = broken_eq;
        count = sizeof(broken_eq)/sizeof(broken_eq[0]);
    } else {
        bands = punch_eq;
        count = sizeof(punch_eq)/sizeof(punch_eq[0]);
    }
    for(unsigned i=0; i<count; ++i) y = bell(&bands[i], &stream.eq[i], y);
    if(model <= PAIR) return filter(&contour_air, &stream.top, y);
    if(model >= PUNCH_DI) return filter(&drop_low_pass, &stream.top, y);
    return y;
}

static float contour_sample(float x)
{
    int model = stream.model;
    int adaptive = model >= STEEL, drop = model >= PUNCH_DI;
    const AttackSetting *c = &attacks[drop ? 2 : adaptive];
    const Voicing *v = &voicings[model <= PAIR ? 0 : model == STEEL ? 1 :
                                model == BROKEN_MID ? 3 : 2];
    ContourState *s = &stream.contour;
    if(adaptive) {
        track_attack(&stream.advance, c, x);
        stream.depth += 0.0551124401f*(stream.advance.punch-stream.depth);
    }
    float voiced = voiced_input(&stream.pickup, v, x, drop, adaptive ? stream.depth : 0.0f);
    if(adaptive) voiced = compress(voiced, drop);
    else voiced = x + stream.model_mix*(voiced-x);

    /* LR4 at 180 and 1500 Hz. Align low to the phase of the second split. */
    float clean = track_attack(&stream.attack, c, voiced);
    float low, mid, band;
    float rest = split(&low_split, &s->low1, &s->low2, clean, &low);
    section(&mid_split, &s->match, low, &band);
    low -= 2.0f*mid_split.mix*band;
    float high = split(&mid_split, &s->mid1, &s->mid2, rest, &mid);
    float punch = stream.attack.punch;
    if(adaptive) punch = maximum(punch, reattack(&stream.repeat, high, stream.peak, c->decay));
    float emphasis = v->clank*punch;
    float mids = v->growl*(1.65f*filter(&growl, &s->growl, mid) -
                           0.55f*filter(&box, &s->box, mid));
    float y = v->bass*low + mid + mids + high + v->brightness*filter(&presence, &s->presence, high);
    y += emphasis*1.25f*filter(&c->ring, &s->ring, high);
    if(model >= PUNCH_CLEAN)
        y += drive_return(&stream.drive, mid+high, stream.peak, emphasis, model == BROKEN_MID);
    y += v->click*click_return(s, &c->click, clean, y, stream.peak, adaptive);
    return output_eq(y, model);
}

/* No implicit memset on the freestanding target. */
static void clear_state(void *object, unsigned bytes)
{
    volatile unsigned char *p = (volatile unsigned char *)object;
    for(unsigned i = 0; i < bytes; ++i) p[i] = 0;
}

void clanklab_bb_init(void)
{
    clear_state(&stream, sizeof(stream));
    stream.limit = 1.0f;
}

static void switch_model(int model)
{
    /* A single graph is processed at all times. Route briefly through dry
     * for a bank change. Keep the pickup history and crossover phase while
     * resetting state whose meaning changes with the filter layout. */
    if(model <= PAIR && stream.model <= PAIR) {
        stream.model = model;
        float target = model == PAIR ? 1.0f : 0.0f;
        stream.model_mix += (target-stream.model_mix)*0.0025163549f;
    }
    if(model == stream.model) {
        stream.transition = minimum(1.0f, stream.transition + 1.0f/256.0f);
        return;
    }
    stream.transition -= 1.0f/128.0f;
    if(stream.transition > 0.0f) return;
    stream.transition = 0.0f;
    if(stream.model <= PAIR || model <= PAIR) {
        clear_state(&stream.repeat, sizeof(stream.repeat));
        clear_state(&stream.advance, sizeof(stream.advance));
        stream.depth = stream.compression = 0.0f;
    }
    clear_state(&stream.drive, sizeof(stream.drive));
    clear_state(stream.eq, sizeof(stream.eq));
    clear_state(&stream.top, sizeof(stream.top));
    stream.model = model;
    stream.model_mix = model == PAIR ? 1.0f : 0.0f;
}

void clanklab_bb_process(const float *input, float *output, unsigned frames,
                         int model, int bypass)
{
    if(!frames) return;
    if(model < CONTOUR || model > BROKEN_MID) model = CONTOUR;
    float target_wet = bypass ? 0.0f : 1.0f;
    if(!stream.started) {
        stream.model = model;
        stream.model_mix = model == PAIR ? 1.0f : 0.0f;
        stream.transition = 1.0f;
        stream.wet = target_wet;
        stream.started = 1;
    }

    for(unsigned i = 0; i < frames; ++i) {
        /* IEEE bits keep the invalid-input check effective under fast-math. */
        union { float sample; unsigned bits; } raw;
        raw.sample = input[i];
        float x = (raw.bits & 0x7fffffffu) <= 0x41000000u ? raw.sample : 0.0f;
        stream.peak = maximum(magnitude(x), stream.peak*0.999622166f);
        switch_model(model);
        float fx = contour_sample(x);

        stream.wet += (target_wet - stream.wet)*0.0025163549f;
        stream.fade = minimum(1.0f, stream.fade + 0.000647878216f);
        float y = (x + (fx-x)*stream.transition*stream.wet)*0.0630957335f*stream.fade;
        float level = magnitude(y);
        stream.limit = 1.0f + (stream.limit-1.0f)*0.999676108f;
        if(level > 0.89125f) stream.limit = minimum(stream.limit, 0.89125f/level);
        output[i] = y*stream.limit;
    }
}
