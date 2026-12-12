namespace Tptre4.Models
{
    public class Option
    {
        public string Label { get; }
        public byte[] Values { get; }

        public Option(string label, string hex)
        {
            Label = label;
            if (string.IsNullOrWhiteSpace(hex))
            {
                Values = [];
            }
            else
            {
                string[] parts = hex.Split([' '], StringSplitOptions.RemoveEmptyEntries);
                Values = new byte[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    Values[i] = Convert.ToByte(parts[i], 16);
                }
            }
        }
    }
}
