namespace FarolMl.Domain;

public static class SeedIds
{
    public static readonly Guid SettingsId = Guid.Parse("01a28b99-2801-7001-8000-000000000001");
    public static readonly Guid ExampleStoreId = Guid.Parse("01a28b99-2802-7002-8000-000000000002");
    public static readonly Guid SecondExampleStoreId = Guid.Parse("01a28b99-2803-7003-8000-000000000003");

    private static readonly IReadOnlyDictionary<string, Guid> ExamplePhotos =
        new Dictionary<string, Guid>
        {
            ["alternador"] = Guid.Parse("01a28b99-2864-7064-8006-000000000064"),
            ["amortecedor"] = Guid.Parse("01a28b99-2865-7065-8006-000000000065"),
            ["amortecedor-diant"] = Guid.Parse("01a28b99-2866-7066-8006-000000000066"),
            ["bateria"] = Guid.Parse("01a28b99-2867-7067-8006-000000000067"),
            ["bomba"] = Guid.Parse("01a28b99-2868-7068-8006-000000000068"),
            ["correia"] = Guid.Parse("01a28b99-2869-7069-8006-000000000069"),
            ["embreagem"] = Guid.Parse("01a28b99-286a-706a-8006-00000000006a"),
            ["farol"] = Guid.Parse("01a28b99-286b-706b-8006-00000000006b"),
            ["pastilha"] = Guid.Parse("01a28b99-286c-706c-8006-00000000006c"),
            ["radiador"] = Guid.Parse("01a28b99-286d-706d-8006-00000000006d"),
            ["retrovisor"] = Guid.Parse("01a28b99-286e-706e-8006-00000000006e"),
            ["notebook"] = Guid.Parse("01a28b99-286f-706f-8006-00000000006f"),
            ["gpu"] = Guid.Parse("01a28b99-2870-7070-8007-000000000070"),
            ["ssd"] = Guid.Parse("01a28b99-2871-7071-8007-000000000071"),
            ["monitor"] = Guid.Parse("01a28b99-2872-7072-8007-000000000072"),
            ["ram"] = Guid.Parse("01a28b99-2873-7073-8007-000000000073"),
        };

    public static Guid? Photo(string name) =>
        ExamplePhotos.TryGetValue(name, out var id) ? id : null;
}
