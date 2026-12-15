namespace ClaimBridge.Domain.Authorization;

public static class RoleNames
{
    public const string SystemAdmin = "SystemAdmin";
    public const string OperationsManager = "OperationsManager";
    public const string ClaimsExecutive = "ClaimsExecutive";
    public const string DocumentationExecutive = "DocumentationExecutive";
    public const string KycExecutive = "KycExecutive";
    public const string BackOfficeExecutive = "BackOfficeExecutive";
    public const string FinancialAnalyst = "FinancialAnalyst";
    public const string CustomerServiceAssociate = "CustomerServiceAssociate";

    public static readonly IReadOnlyList<(string Name, string Description)> All =
    [
        (SystemAdmin, "Full platform administration, user management, roles, and configuration."),
        (OperationsManager, "Approves/rejects claims, oversees escalations, workload, and MIS reporting."),
        (ClaimsExecutive, "Registers claims, reviews submissions, and progresses operational claim lifecycle."),
        (DocumentationExecutive, "Verifies uploaded claim documents, manages checklists, and requests replacements."),
        (KycExecutive, "Manages customer KYC verification and identity proof validation."),
        (BackOfficeExecutive, "Handles operational cases, internal notes, and inter-team handoffs."),
        (FinancialAnalyst, "Reviews claim payout amounts, compliance audits, and financial MIS reports."),
        (CustomerServiceAssociate, "Manages customer support tickets, communication history, and inquiries.")
    ];
}

public static class Permissions
{
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string DepartmentsManage = "departments.manage";
    public const string CustomersRead = "customers.read";
    public const string CustomersWrite = "customers.write";
    public const string PoliciesRead = "policies.read";
    public const string PoliciesWrite = "policies.write";
    public const string ClaimsRead = "claims.read";
    public const string ClaimsWrite = "claims.write";
    public const string ClaimsTransition = "claims.transition";
    public const string ClaimsApprove = "claims.approve";
    public const string DocumentsRead = "documents.read";
    public const string DocumentsUpload = "documents.upload";
    public const string DocumentsVerify = "documents.verify";
    public const string CasesRead = "cases.read";
    public const string CasesWrite = "cases.write";
    public const string CasesEscalate = "cases.escalate";
    public const string SupportRead = "support.read";
    public const string SupportWrite = "support.write";
    public const string AuditRead = "audit.read";
    public const string ReportsRead = "reports.read";
    public const string AdminSettings = "admin.settings";

    public static readonly IReadOnlyList<string> All =
    [
        UsersManage, RolesManage, DepartmentsManage,
        CustomersRead, CustomersWrite,
        PoliciesRead, PoliciesWrite,
        ClaimsRead, ClaimsWrite, ClaimsTransition, ClaimsApprove,
        DocumentsRead, DocumentsUpload, DocumentsVerify,
        CasesRead, CasesWrite, CasesEscalate,
        SupportRead, SupportWrite,
        AuditRead, ReportsRead, AdminSettings
    ];

    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> DefaultRolePermissions =
        new Dictionary<string, IReadOnlyList<string>>
        {
            [RoleNames.SystemAdmin] = All,
            [RoleNames.OperationsManager] =
            [
                UsersManage, CustomersRead, PoliciesRead,
                ClaimsRead, ClaimsTransition, ClaimsApprove,
                DocumentsRead, DocumentsVerify,
                CasesRead, CasesWrite, CasesEscalate,
                SupportRead, SupportWrite,
                AuditRead, ReportsRead
            ],
            [RoleNames.ClaimsExecutive] =
            [
                CustomersRead, PoliciesRead,
                ClaimsRead, ClaimsWrite, ClaimsTransition,
                DocumentsRead, DocumentsUpload,
                CasesRead, CasesWrite,
                SupportRead
            ],
            [RoleNames.DocumentationExecutive] =
            [
                CustomersRead, PoliciesRead, ClaimsRead,
                DocumentsRead, DocumentsUpload, DocumentsVerify,
                CasesRead, CasesWrite
            ],
            [RoleNames.KycExecutive] =
            [
                CustomersRead, CustomersWrite, PoliciesRead,
                DocumentsRead, DocumentsUpload, DocumentsVerify
            ],
            [RoleNames.BackOfficeExecutive] =
            [
                CustomersRead, PoliciesRead, ClaimsRead,
                DocumentsRead, CasesRead, CasesWrite, CasesEscalate,
                SupportRead
            ],
            [RoleNames.FinancialAnalyst] =
            [
                CustomersRead, PoliciesRead, ClaimsRead, ClaimsApprove,
                DocumentsRead, AuditRead, ReportsRead
            ],
            [RoleNames.CustomerServiceAssociate] =
            [
                CustomersRead, CustomersWrite, PoliciesRead, ClaimsRead,
                DocumentsRead, SupportRead, SupportWrite
            ]
        };
}
