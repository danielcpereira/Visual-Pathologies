using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VisualPathologies.Metrics
{
    // Small append-only CSV writer. Writes the header only when the file is new.
    public class CsvFile : IDisposable
    {
        private readonly StreamWriter writer;

        public CsvFile(string path, params string[] header)
        {
            bool isNew = !File.Exists(path);
            writer = new StreamWriter(path, true, new UTF8Encoding(false));
            if (isNew)
                WriteRow(header);
        }

        public void WriteRow(params object[] values)
        {
            writer.WriteLine(string.Join(",", values.Select(Format)));
            writer.Flush(); // keep the data if the app is closed abruptly
        }

        private static string Format(object value)
        {
            string s;
            if (value is float f) s = f.ToString("0.####", CultureInfo.InvariantCulture);
            else if (value is double d) s = d.ToString("0.####", CultureInfo.InvariantCulture);
            else s = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

            if (s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0)
                s = "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        public void Dispose()
        {
            writer?.Dispose();
        }
    }
}
