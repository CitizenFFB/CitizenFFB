static class ShipCatalog
{
    static readonly Dictionary<string,int> sizes=new(StringComparer.OrdinalIgnoreCase);
    static ShipCatalog()
    {
        using var reader=new StreamReader(typeof(ShipCatalog).Assembly.GetManifestResourceStream("Ships.csv"));
        reader.ReadLine();
        while(reader.ReadLine() is string row)
        {
            var fields=row.Split(',',3);
            sizes.Add(fields[0],fields[1] switch {
                "Small"=>0,"Medium"=>1,"Large"=>2,"Capital"=>3,
                _=>throw new InvalidDataException(row)
            });
        }
        foreach(var pair in sizes.ToArray())
            if(pair.Key.Contains("_GS",StringComparison.Ordinal))
                sizes.TryAdd(pair.Key.Replace("_GS",""),pair.Value);
    }
    public static int? Find(string key)=>sizes.TryGetValue(key,out int size)?size:null;
}
