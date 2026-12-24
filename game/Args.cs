using Lub;

// 起動のときに渡した語 (lub Game.csproj -- cam=3 nohud)
static class Args
{
    // cam=3 なら Value("cam") は "3"、nohud だけなら Value("nohud") は ""、無ければ null
    public static string? Value(string name)
    {
        foreach (var word in App.Args())
        {
            if (word == name) return "";
            if (word.Cut("=") is { } setting && setting.Before == name) return setting.After;
        }
        return null;
    }
}
