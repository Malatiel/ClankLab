# BlackBox audio checks

The two C tests run on a host with a C99 compiler. From the root of the integrated BlackBox 2.6.0 source archive, follow its `BUILD.md`. In a ClankLab checkout with an already patched OpenPocket tree, run the following from the ClankLab root. Set `OPENPOCKET` to that tree and `WORK` to an empty scratch directory.

```sh
cc -std=c99 -O2 -Wall -Wextra -Werror -Ifirmware/blackbox \
  tests/blackbox/kernel_test.c firmware/blackbox/clanklab_bb.c -o "$WORK/kernel"
"$WORK/kernel"
cc -std=c99 -O2 -fno-builtin -I"$OPENPOCKET/engine" \
  tests/blackbox/openpocket_integration.c "$OPENPOCKET/engine/px_dsp.c" \
  "$OPENPOCKET/engine/clanklab_bb.c" "$OPENPOCKET/firmware/px_math.c" -lm -o "$WORK/integration"
"$WORK/integration"
```

Both programs return zero on success or the source line of the first failed check.

## Windows reference

Use the Windows 2.6.0 sources. From the repository root in PowerShell, set `$work` to an empty scratch directory. The test compiles a separate entry point and uses a synthetic mono input. It never opens an audio device.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe `
  /main:ClankLab.WindowsReference /platform:x64 /optimize+ /unsafe /codepage:65001 /warn:4 /warnaserror+ `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Web.Extensions.dll `
  "/out:$work\WindowsReference.exe" 'src\*.cs' 'dsp\Steel.h' 'dsp\Voice.h' 'tests\blackbox\WindowsReference.cs'
if ($LASTEXITCODE -ne 0) { throw 'Reference build failed' }
& "$work\WindowsReference.exe" "$work\reference.bin"
```

On Linux, point `WORK` to the same directory containing `reference.bin`. Use a little-endian host and Python 3. The comparison loads your locally compiled C library.

```sh
cc -O2 -std=c99 -fPIC -shared firmware/blackbox/clanklab_bb.c -o "$WORK/kernel.so"
python3 -B tests/blackbox/compare.py "$WORK/kernel.so" "$WORK/reference.bin"
```

This compares the isolated processor at 44.1 kHz without timing shifts or fitted gain. OpenPocket applies its own DC filters and output limiter. Timing, converters and firmware behaviour on the physical pedal require a separate bench test.
