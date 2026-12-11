using System;
using System.IO;

namespace ClankLab
{
    internal static class NamFileTests
    {
        internal static void Run(string scratch)
        {
            string path=Path.Combine(scratch, "nam-file-test-" + Guid.NewGuid().ToString("N") + ".nam");
            try
            {
                using(var data=new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
                ExpectUnsupported(path);
                // Correct length alone cannot establish the model's architecture or identity.
                using(var data=File.OpenWrite(path)) data.SetLength(302949);
                ExpectUnsupported(path);
                using(var data=File.OpenWrite(path)) data.SetLength(302950);
                ExpectUnsupported(path);
            }
            finally { if(File.Exists(path)) File.Delete(path); }
        }

        static void ExpectUnsupported(string path)
        {
            try { NamFile.Load(path); }
            catch(InvalidDataException) { return; }
            throw new InvalidOperationException("Accepted an unverified model export.");
        }

        internal static void VerifyActual(string path)
        {
            NamModel model=NamFile.Load(path);
            if(model.Name!="Dingwall Bridge v7.1.1")
                throw new InvalidOperationException("Unexpected Allomorph profile.");
            var first=model.CreateRuntime();
            var second=model.CreateRuntime();
            float peak=0.0f;
            for(int i=0;i<4096;++i)
            {
                float input=i==100 ? 0.1f : 0.0f;
                float output=first.Process(input);
                if(float.IsNaN(output) || float.IsInfinity(output) || output!=second.Process(input))
                    throw new InvalidOperationException("Independent NAM renderers disagree or returned invalid audio.");
                peak=Math.Max(peak,Math.Abs(output));
            }
            if(peak<0.00001f) throw new InvalidOperationException("The verified NAM model returned silence.");
        }
    }
}
