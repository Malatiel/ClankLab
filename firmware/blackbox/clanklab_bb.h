#ifndef CLANKLAB_BB_H
#define CLANKLAB_BB_H

#ifdef __cplusplus
extern "C" {
#endif

/* Single mono stream at 44100 Hz. Reset before processing.
 * Input and output use normalized float and may share the same buffer.
 * model: 0 = Contour, 1 = Pair + booster. bypass: 1 = dry.
 * Both profiles and bypass include the desktop preset's -24 dB output trim.
 * Subsequent parameter changes are smoothed. Zero frames preserve state. */
void clanklab_bb_init(void);
void clanklab_bb_process(const float *input, float *output, unsigned frames,
                         int model, int bypass);

#ifdef __cplusplus
}
#endif

#endif
