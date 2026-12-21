"""Compare the isolated BlackBox kernel with WindowsReference.exe on the same mono DI."""

import ctypes
import math
import os
import struct
import sys


RATE = 44100
BLOCK = 64
FRAMES = BLOCK * 3000
PROFILES = (
    # Pedal slot, model, bypass, factory sound
    (25, 0, 1, "Dry"),
    (26, 0, 0, "Contour"),
    (27, 1, 0, "Pair + Booster"),
    (28, 2, 0, "Steel Pedal"),
    (29, 3, 0, "Punch DI"),
    (30, 4, 0, "Punch Clean"),
    (31, 5, 0, "Broken Mid"),
)
Samples = ctypes.c_float * FRAMES
Buffer = ctypes.c_float * BLOCK


def read_fixture(path):
    header = struct.pack("<4sIII", b"CL26", RATE, FRAMES, len(PROFILES))
    with open(path, "rb") as stream:
        if stream.read(len(header)) != header or sys.byteorder != "little":
            raise ValueError("Expected a ClankLab 2.6 reference and a little-endian host")
        tracks = []
        for _ in range(1 + len(PROFILES)):
            data = Samples.from_buffer_copy(stream.read(ctypes.sizeof(Samples)))
            if not all(map(math.isfinite, data)):
                raise ValueError("Non-finite reference sample")
            tracks.append(data)
        if stream.read(1):
            raise ValueError("Unexpected trailing reference data")
    return tracks


def render(kernel, source, model, bypass):
    kernel.clanklab_bb_init()
    result = Samples.from_buffer_copy(source)
    for offset in range(0, ctypes.sizeof(result), ctypes.sizeof(Buffer)):
        # OpenPocket processes the EQ block in place.
        block = Buffer.from_buffer(result, offset)
        kernel.clanklab_bb_process(block, block, BLOCK, model, bypass)
    return result


def compare(reference, actual, bypass):
    # Both raw outputs contain the desktop -24 dB trim. Apply OpenPocket's
    # compensation to both, without fitting gain or shifting samples.
    gain = 15.8489319
    ref_power = power = cross = noise = peak_error = ref_peak = 0.0
    for x, y in zip(reference, actual):
        if not math.isfinite(y):
            raise ValueError("Non-finite pedal sample")
        x *= gain
        y *= gain
        ref_power += x * x
        power += y * y
        cross += x * y
        noise += (x - y) ** 2
        peak_error = max(peak_error, abs(x - y))
        ref_peak = max(ref_peak, abs(x))
    if not ref_power or not power:
        raise ValueError("Silent reference or pedal output")
    corr = cross / math.sqrt(ref_power * power)
    snr = 10 * math.log10(ref_power / noise) if noise else math.inf
    level = 10 * math.log10(power / FRAMES)
    delta = 10 * math.log10(power / ref_power)
    # Allow single-precision filter error. Also bound isolated attack errors
    # that could disappear in an average over the full riff.
    passed = (corr >= .99998 and snr >= (95 if bypass else 45)
              and abs(delta) <= .03 and peak_error <= .02 * ref_peak)
    return passed, corr, snr, peak_error, level, delta


def main(library, fixture):
    source, *references = read_fixture(fixture)
    kernel = ctypes.CDLL(os.path.abspath(library))
    samples = ctypes.POINTER(ctypes.c_float)
    kernel.clanklab_bb_init.argtypes = []
    kernel.clanklab_bb_init.restype = None
    kernel.clanklab_bb_process.argtypes = [samples, samples, ctypes.c_uint, ctypes.c_int, ctypes.c_int]
    kernel.clanklab_bb_process.restype = None

    print("Slot Preset             Corr(0)    SNR dB  Max |err|  RMS dBFS  Delta dB")
    failed = False
    for (slot, model, bypass, name), ref in zip(PROFILES, references):
        output = render(kernel, source, model, bypass)
        try:
            passed, corr, snr, peak, level, delta = compare(ref, output, bypass)
        except ValueError as error:
            print(f"{slot:4} {name:16} FAIL  {error}")
            failed = True
            continue
        print(f"{slot:4} {name:16} {corr:9.7f} {snr:9.2f} {peak:10.3g} "
              f"{level:9.3f} {delta:+9.4f}  {'PASS' if passed else 'FAIL'}")
        failed |= not passed
    return int(failed)


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit("Usage: python3 compare.py <trusted kernel library> <reference file>")
    try:
        sys.exit(main(*sys.argv[1:]))
    except (OSError, ValueError, AttributeError) as error:
        sys.exit(f"Comparison failed: {error}")
