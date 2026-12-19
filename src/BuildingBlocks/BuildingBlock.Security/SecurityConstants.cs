namespace BuildingBlock.Security;

public static class EShopRoles
{
    public const string Customer = "Customer";
    public const string CatalogManager = "CatalogManager";
    public const string Administrator = "Administrator";
}

public static class EShopPolicies
{
    public const string CatalogRead = "catalog.read";
    public const string CatalogWrite = "catalog.write";
    public const string CatalogImport = "catalog.import";
}
