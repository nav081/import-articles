namespace ImportArticles.Api.Security;

public static class Permissions
{
    public const string PolicyPrefix = "perm:";

    public const string AdminAccess = "admin.access";
    public const string ArticlesWrite = "articles.write";
    public const string ArticlesPublish = "articles.publish";
    public const string ArticlesManageAll = "articles.manage_all";
    public const string CategoriesManage = "categories.manage";
    public const string LandedCostManage = "landed_cost.manage";
    public const string OrdersViewAll = "orders.view_all";
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string PaymentsManage = "payments.manage";
    public const string EmailManage = "email.manage";
    public const string OrdersRefund = "orders.refund";
    public const string AuditView = "audit.view";

    public const string AdminRoleName = "Admin";
    public const string MemberRoleName = "Member";

    public static readonly IReadOnlyDictionary<string, string> Descriptions = new Dictionary<string, string>
    {
        [AdminAccess] = "Open the admin panel",
        [ArticlesWrite] = "Create and edit own articles and submit them for review",
        [ArticlesPublish] = "Publish or unpublish articles",
        [ArticlesManageAll] = "Edit and delete any author's article",
        [CategoriesManage] = "Manage article categories",
        [LandedCostManage] = "Edit the exchange rate, duty and freight rates behind landed-cost quotes",
        [OrdersViewAll] = "View all customer orders",
        [UsersManage] = "Manage members, their roles and status",
        [RolesManage] = "Create roles and assign permissions",
        [PaymentsManage] = "Enable payment gateways and manage their API keys",
        [EmailManage] = "Configure the mail server used to send password reset codes",
        [OrdersRefund] = "Refund paid orders through the payment gateway",
        [AuditView] = "View the audit log of admin changes",
    };

    public static readonly IReadOnlyDictionary<string, (string Description, string[] Permissions)> DefaultRoles =
        new Dictionary<string, (string Description, string[] Permissions)>
        {
            [AdminRoleName] = ("Full access to everything", Descriptions.Keys.ToArray()),
            ["Editor"] = ("Reviews, publishes and manages all articles and products", [AdminAccess, ArticlesWrite, ArticlesPublish, ArticlesManageAll, CategoriesManage, OrdersViewAll]),
            ["Author"] = ("Writes articles and products and submits them for review", [AdminAccess, ArticlesWrite]),
            [MemberRoleName] = ("Registered customer who can buy priced articles", []),
        };

    public static bool IsValid(string permission) => Descriptions.ContainsKey(permission);
}
