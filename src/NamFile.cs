using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace ClankLab
{
    internal sealed class NamModel
    {
        internal readonly string Name;
        readonly float[] weights;

        internal NamModel(string name, float[] weights)
        {
            if(weights==null || weights.Length!=NamWaveNet.WeightCount)
                throw new ArgumentException("Unexpected A2-Lite weight count.", "weights");
            Name=name;
            this.weights=(float[])weights.Clone();
        }

        internal NamWaveNet CreateRuntime() { return new NamWaveNet(weights); }
    }

    internal static class NamFile
    {
        // Author's 34in_preamp_soapbar manifest, Allomorph commit 36fcb4f0.
        // The fixed renderer implements exactly this file's Lite topology. Pin the
        // export before parsing so another NAM configuration cannot be misrendered.
        const int ExportBytes=302949;
        const string ExportSha256="24D3A258BAA09BC275D059F0E9CA33127A8D16A406C08D54C75786A699558B55";

        static InvalidDataException Unsupported()
        {
            return new InvalidDataException(UiText.Pick(
                "Choose the original Dingwall Bridge v7.1.1 NAM file from Allomorph's Preamp Soapbar Bass pack.",
                "Выберите исходный NAM-файл Dingwall Bridge v7.1.1 из набора Allomorph Preamp Soapbar Bass."));
        }

        internal static NamModel Load(string path)
        {
            byte[] data;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var reader=new BinaryReader(file))
            {
                if(file.Length!=ExportBytes) throw Unsupported();
                data=reader.ReadBytes(ExportBytes);
                if(data.Length!=ExportBytes || file.ReadByte()!=-1) throw Unsupported();
            }
            using(var sha=SHA256.Create())
            {
                string digest=BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
                if(digest!=ExportSha256) throw Unsupported();
            }

            var json=new JavaScriptSerializer { MaxJsonLength=ExportBytes, RecursionLimit=32 };
            string text=new UTF8Encoding(false,true).GetString(data);
            var root=(Dictionary<string,object>)json.DeserializeObject(text);
            var config=(Dictionary<string,object>)root["config"];
            var submodels=(object[])config["submodels"];
            var lite=(Dictionary<string,object>)((Dictionary<string,object>)submodels[0])["model"];
            var values=(object[])lite["weights"];
            if((string)lite["architecture"]!="WaveNet" || (int)lite["sample_rate"]!=48000 ||
                values.Length!=NamWaveNet.WeightCount) throw Unsupported();
            var weights=new float[values.Length];
            for(int i=0;i<weights.Length;++i)
                weights[i]=Convert.ToSingle(values[i], CultureInfo.InvariantCulture);

            var metadata=(Dictionary<string,object>)root["metadata"];
            return new NamModel((string)metadata["model_name"],weights);
        }
    }
}
