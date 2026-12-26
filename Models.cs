namespace EzLAN;

// A folder shared from THIS PC.
public class ShareEntry
{
    public string Name { get; set; }
    public string FolderPath { get; set; }

    public override string ToString()
    {
        return Name + "   -   " + FolderPath;
    }
}

// A folder shared by ANOTHER PC (found by discovery).
public class RemoteShare
{
    public string Host { get; set; }
    public string Ip { get; set; }
    public string Share { get; set; }

    public string Key
    {
        get { return Ip + "|" + Share; }
    }

    public override string ToString()
    {
        return Host + "   -   " + Share + "   (" + Ip + ")";
    }
}
