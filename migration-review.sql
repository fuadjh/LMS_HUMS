IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] uniqueidentifier NOT NULL,
        [NationalId] nvarchar(50) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] uniqueidentifier NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AspNetUsers_NationalId] ON [AspNetUsers] ([NationalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008170932_InitialIdentitySchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261008170932_InitialIdentitySchema', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE TABLE [AccessScopes] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(100) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        [ParentScopeId] uniqueidentifier NULL,
        CONSTRAINT [PK_AccessScopes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AccessScopes_AccessScopes_ParentScopeId] FOREIGN KEY ([ParentScopeId]) REFERENCES [AccessScopes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE TABLE [Permissions] (
        [Id] uniqueidentifier NOT NULL,
        [Key] nvarchar(150) NOT NULL,
        [Description] nvarchar(500) NOT NULL,
        CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(100) NOT NULL,
        [DisplayName] nvarchar(200) NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE TABLE [RolePermissions] (
        [RoleId] uniqueidentifier NOT NULL,
        [PermissionId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [PermissionId]),
        CONSTRAINT [FK_RolePermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE TABLE [UserRoleAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        [ScopeId] uniqueidentifier NOT NULL,
        [IsEnabled] bit NOT NULL,
        CONSTRAINT [PK_UserRoleAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserRoleAssignments_AccessScopes_ScopeId] FOREIGN KEY ([ScopeId]) REFERENCES [AccessScopes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserRoleAssignments_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserRoleAssignments_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AccessScopes_Code] ON [AccessScopes] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE INDEX [IX_AccessScopes_ParentScopeId] ON [AccessScopes] ([ParentScopeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Permissions_Key] ON [Permissions] ([Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE INDEX [IX_RolePermissions_PermissionId] ON [RolePermissions] ([PermissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Code] ON [Roles] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE INDEX [IX_UserRoleAssignments_RoleId] ON [UserRoleAssignments] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE INDEX [IX_UserRoleAssignments_ScopeId] ON [UserRoleAssignments] ([ScopeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UserRoleAssignments_UserId_RoleId_ScopeId] ON [UserRoleAssignments] ([UserId], [RoleId], [ScopeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008180222_AccessControlSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261008180222_AccessControlSchema', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE TABLE [OpenIddictApplications] (
        [Id] uniqueidentifier NOT NULL,
        [ApplicationType] nvarchar(50) NULL,
        [ClientId] nvarchar(100) NULL,
        [ClientSecret] nvarchar(max) NULL,
        [ClientType] nvarchar(50) NULL,
        [ConcurrencyToken] nvarchar(50) NULL,
        [ConsentType] nvarchar(50) NULL,
        [DisplayName] nvarchar(max) NULL,
        [DisplayNames] nvarchar(max) NULL,
        [JsonWebKeySet] nvarchar(max) NULL,
        [Permissions] nvarchar(max) NULL,
        [PostLogoutRedirectUris] nvarchar(max) NULL,
        [Properties] nvarchar(max) NULL,
        [RedirectUris] nvarchar(max) NULL,
        [Requirements] nvarchar(max) NULL,
        [Settings] nvarchar(max) NULL,
        CONSTRAINT [PK_OpenIddictApplications] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE TABLE [OpenIddictScopes] (
        [Id] uniqueidentifier NOT NULL,
        [ConcurrencyToken] nvarchar(50) NULL,
        [Description] nvarchar(max) NULL,
        [Descriptions] nvarchar(max) NULL,
        [DisplayName] nvarchar(max) NULL,
        [DisplayNames] nvarchar(max) NULL,
        [Name] nvarchar(200) NULL,
        [Properties] nvarchar(max) NULL,
        [Resources] nvarchar(max) NULL,
        CONSTRAINT [PK_OpenIddictScopes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE TABLE [OpenIddictAuthorizations] (
        [Id] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NULL,
        [ConcurrencyToken] nvarchar(50) NULL,
        [CreationDate] datetime2 NULL,
        [Properties] nvarchar(max) NULL,
        [Scopes] nvarchar(max) NULL,
        [Status] nvarchar(50) NULL,
        [Subject] nvarchar(400) NULL,
        [Type] nvarchar(50) NULL,
        CONSTRAINT [PK_OpenIddictAuthorizations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OpenIddictAuthorizations_OpenIddictApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [OpenIddictApplications] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE TABLE [OpenIddictTokens] (
        [Id] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NULL,
        [AuthorizationId] uniqueidentifier NULL,
        [ConcurrencyToken] nvarchar(50) NULL,
        [CreationDate] datetime2 NULL,
        [ExpirationDate] datetime2 NULL,
        [Payload] nvarchar(max) NULL,
        [Properties] nvarchar(max) NULL,
        [RedemptionDate] datetime2 NULL,
        [ReferenceId] nvarchar(100) NULL,
        [Status] nvarchar(50) NULL,
        [Subject] nvarchar(400) NULL,
        [Type] nvarchar(150) NULL,
        CONSTRAINT [PK_OpenIddictTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OpenIddictTokens_OpenIddictApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [OpenIddictApplications] ([Id]),
        CONSTRAINT [FK_OpenIddictTokens_OpenIddictAuthorizations_AuthorizationId] FOREIGN KEY ([AuthorizationId]) REFERENCES [OpenIddictAuthorizations] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpenIddictApplications_ClientId] ON [OpenIddictApplications] ([ClientId]) WHERE [ClientId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE INDEX [IX_OpenIddictAuthorizations_ApplicationId_Status_Subject_Type] ON [OpenIddictAuthorizations] ([ApplicationId], [Status], [Subject], [Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpenIddictScopes_Name] ON [OpenIddictScopes] ([Name]) WHERE [Name] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE INDEX [IX_OpenIddictTokens_ApplicationId_Status_Subject_Type] ON [OpenIddictTokens] ([ApplicationId], [Status], [Subject], [Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    CREATE INDEX [IX_OpenIddictTokens_AuthorizationId] ON [OpenIddictTokens] ([AuthorizationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpenIddictTokens_ReferenceId] ON [OpenIddictTokens] ([ReferenceId]) WHERE [ReferenceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009094853_OpenIddictSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261009094853_OpenIddictSchema', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017084904_AddWorkItems'
)
BEGIN
    CREATE TABLE [WorkItems] (
        [Id] uniqueidentifier NOT NULL,
        [ScopeId] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Status] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_WorkItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_WorkItems_AccessScopes_ScopeId] FOREIGN KEY ([ScopeId]) REFERENCES [AccessScopes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017084904_AddWorkItems'
)
BEGIN
    CREATE INDEX [IX_WorkItems_ScopeId] ON [WorkItems] ([ScopeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017084904_AddWorkItems'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261017084904_AddWorkItems', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    CREATE TABLE [UserAccessBundles] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [ScopeSelectionMode] int NOT NULL,
        [IsEnabled] bit NOT NULL,
        CONSTRAINT [PK_UserAccessBundles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserAccessBundles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    CREATE TABLE [UserAccessBundleRoles] (
        [BundleId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_UserAccessBundleRoles] PRIMARY KEY ([BundleId], [RoleId]),
        CONSTRAINT [FK_UserAccessBundleRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserAccessBundleRoles_UserAccessBundles_BundleId] FOREIGN KEY ([BundleId]) REFERENCES [UserAccessBundles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    CREATE TABLE [UserAccessBundleScopes] (
        [BundleId] uniqueidentifier NOT NULL,
        [ScopeId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_UserAccessBundleScopes] PRIMARY KEY ([BundleId], [ScopeId]),
        CONSTRAINT [FK_UserAccessBundleScopes_AccessScopes_ScopeId] FOREIGN KEY ([ScopeId]) REFERENCES [AccessScopes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserAccessBundleScopes_UserAccessBundles_BundleId] FOREIGN KEY ([BundleId]) REFERENCES [UserAccessBundles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    CREATE INDEX [IX_UserAccessBundleRoles_RoleId] ON [UserAccessBundleRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    CREATE INDEX [IX_UserAccessBundles_UserId_IsEnabled] ON [UserAccessBundles] ([UserId], [IsEnabled]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    CREATE INDEX [IX_UserAccessBundleScopes_ScopeId] ON [UserAccessBundleScopes] ([ScopeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261020182917_AddUserAccessBundles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261020182917_AddUserAccessBundles', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022122606_AddBundleSortOrderAndBackfillLegacyAssignments'
)
BEGIN
    ALTER TABLE [UserAccessBundles] ADD [SortOrder] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022122606_AddBundleSortOrderAndBackfillLegacyAssignments'
)
BEGIN
    DECLARE @LegacyAssignments TABLE
    (
        AssignmentId uniqueidentifier NOT NULL PRIMARY KEY,
        BundleId uniqueidentifier NOT NULL,
        UserId uniqueidentifier NOT NULL,
        RoleId uniqueidentifier NOT NULL,
        ScopeId uniqueidentifier NOT NULL,
        IsEnabled bit NOT NULL,
        BundleName nvarchar(200) NOT NULL,
        SortOrder int NOT NULL
    );

    INSERT INTO @LegacyAssignments
    (
        AssignmentId,
        BundleId,
        UserId,
        RoleId,
        ScopeId,
        IsEnabled,
        BundleName,
        SortOrder
    )
    SELECT
        assignment.Id,
        NEWID(),
        assignment.UserId,
        assignment.RoleId,
        assignment.ScopeId,
        assignment.IsEnabled,
        LEFT(
            CONCAT(role.DisplayName, N' — ', accessScope.DisplayName),
            200),
        CONVERT(
            int,
            ROW_NUMBER() OVER
            (
                PARTITION BY assignment.UserId
                ORDER BY role.Code, accessScope.Code, assignment.Id
            ) - 1)
    FROM dbo.UserRoleAssignments AS assignment
    INNER JOIN dbo.Roles AS role
        ON role.Id = assignment.RoleId
    INNER JOIN dbo.AccessScopes AS accessScope
        ON accessScope.Id = assignment.ScopeId;

    INSERT INTO dbo.UserAccessBundles
    (
        Id,
        UserId,
        Name,
        ScopeSelectionMode,
        IsEnabled,
        SortOrder
    )
    SELECT
        BundleId,
        UserId,
        BundleName,
        1,
        IsEnabled,
        SortOrder
    FROM @LegacyAssignments;

    INSERT INTO dbo.UserAccessBundleRoles (BundleId, RoleId)
    SELECT BundleId, RoleId
    FROM @LegacyAssignments;

    INSERT INTO dbo.UserAccessBundleScopes (BundleId, ScopeId)
    SELECT BundleId, ScopeId
    FROM @LegacyAssignments;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022122606_AddBundleSortOrderAndBackfillLegacyAssignments'
)
BEGIN
    CREATE INDEX [IX_UserAccessBundles_UserId_SortOrder] ON [UserAccessBundles] ([UserId], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022122606_AddBundleSortOrderAndBackfillLegacyAssignments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261022122606_AddBundleSortOrderAndBackfillLegacyAssignments', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022131136_RememberLastAccessProfile'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [LastSelectedAccessBundleId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022131136_RememberLastAccessProfile'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [LastSelectedAccessRoleId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022131136_RememberLastAccessProfile'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [LastSelectedAccessScopeId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022131136_RememberLastAccessProfile'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261022131136_RememberLastAccessProfile', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022142648_AddPlatformSuperAdmin'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [IsPlatformSuperAdmin] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261022142648_AddPlatformSuperAdmin'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261022142648_AddPlatformSuperAdmin', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [FirstName] nvarchar(100) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [LastName] nvarchar(100) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [MustChangePassword] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [OrganizationalCode] nvarchar(50) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [SessionVersion] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    CREATE TABLE [AccountChallenges] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Purpose] nvarchar(50) NOT NULL,
        [Channel] int NOT NULL,
        [ProtectedCode] nvarchar(2048) NOT NULL,
        [UserSessionVersion] int NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [ExpiresUtc] datetime2 NOT NULL,
        [Attempts] int NOT NULL,
        [Consumed] bit NOT NULL,
        [RememberMe] bit NOT NULL,
        [Version] int NOT NULL,
        CONSTRAINT [PK_AccountChallenges] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    CREATE TABLE [AuthenticationPolicies] (
        [Id] int NOT NULL IDENTITY,
        [PublicRegistrationEnabled] bit NOT NULL,
        [RegistrationStartsUtc] datetimeoffset NULL,
        [RegistrationEndsUtc] datetimeoffset NULL,
        [LoginMode] int NOT NULL,
        [RecoveryEnabled] bit NOT NULL,
        [RecoveryChannel] int NOT NULL,
        [Version] int NOT NULL,
        CONSTRAINT [PK_AuthenticationPolicies] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    CREATE TABLE [SecurityAuditEntries] (
        [Id] uniqueidentifier NOT NULL,
        [ActorId] uniqueidentifier NULL,
        [OccurredUtc] datetime2 NOT NULL,
        [Action] nvarchar(100) NOT NULL,
        [Entity] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(200) NOT NULL,
        [ChangedFields] nvarchar(1500) NOT NULL,
        CONSTRAINT [PK_SecurityAuditEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'LoginMode', N'PublicRegistrationEnabled', N'RecoveryChannel', N'RecoveryEnabled', N'RegistrationEndsUtc', N'RegistrationStartsUtc', N'Version') AND [object_id] = OBJECT_ID(N'[AuthenticationPolicies]'))
        SET IDENTITY_INSERT [AuthenticationPolicies] ON;
    EXEC(N'INSERT INTO [AuthenticationPolicies] ([Id], [LoginMode], [PublicRegistrationEnabled], [RecoveryChannel], [RecoveryEnabled], [RegistrationEndsUtc], [RegistrationStartsUtc], [Version])
    VALUES (1, 0, CAST(0 AS bit), 0, CAST(0 AS bit), NULL, NULL, 0)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'LoginMode', N'PublicRegistrationEnabled', N'RecoveryChannel', N'RecoveryEnabled', N'RegistrationEndsUtc', N'RegistrationStartsUtc', N'Version') AND [object_id] = OBJECT_ID(N'[AuthenticationPolicies]'))
        SET IDENTITY_INSERT [AuthenticationPolicies] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    CREATE INDEX [IX_AccountChallenges_UserId_Purpose_CreatedUtc] ON [AccountChallenges] ([UserId], [Purpose], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    CREATE INDEX [IX_SecurityAuditEntries_OccurredUtc] ON [SecurityAuditEntries] ([OccurredUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261103062810_CompleteAdminIdentity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261103062810_CompleteAdminIdentity', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    IF SCHEMA_ID(N'lms') IS NULL EXEC(N'CREATE SCHEMA [lms];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Faculty] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Faculty] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Major] (
        [Id] uniqueidentifier NOT NULL,
        [FacultyId] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Major] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Degree] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Title] nvarchar(120) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Degree] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[AcademicProgram] (
        [Id] uniqueidentifier NOT NULL,
        [MajorId] uniqueidentifier NOT NULL,
        [DegreeId] uniqueidentifier NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_AcademicProgram] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Cohort] (
        [Id] uniqueidentifier NOT NULL,
        [ProgramId] uniqueidentifier NOT NULL,
        [Year] int NOT NULL,
        [Season] int NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Cohort] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Term] (
        [Id] uniqueidentifier NOT NULL,
        [Year] int NOT NULL,
        [Season] int NOT NULL,
        [StartsUtc] datetimeoffset NOT NULL,
        [EndsUtc] datetimeoffset NOT NULL,
        [EnrollOpensUtc] datetimeoffset NOT NULL,
        [EnrollClosesUtc] datetimeoffset NOT NULL,
        [DropOpensUtc] datetimeoffset NOT NULL,
        [DropClosesUtc] datetimeoffset NOT NULL,
        [ClosedUtc] datetimeoffset NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Term] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[InstructorProfile] (
        [Id] uniqueidentifier NOT NULL,
        [MajorId] uniqueidentifier NOT NULL,
        [Classification] nvarchar(100) NOT NULL,
        [CvUrl] nvarchar(600) NULL,
        [AvatarId] uniqueidentifier NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_InstructorProfile] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[StudentProfile] (
        [Id] uniqueidentifier NOT NULL,
        [AvatarId] uniqueidentifier NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_StudentProfile] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[StudyRecord] (
        [Id] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [CohortId] uniqueidentifier NOT NULL,
        [Number] nvarchar(50) NOT NULL,
        [OpenedUtc] datetimeoffset NOT NULL,
        [EndedUtc] datetimeoffset NULL,
        CONSTRAINT [PK_StudyRecord] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[AcademicGrant] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [FacultyId] uniqueidentifier NOT NULL,
        [MajorId] uniqueidentifier NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_AcademicGrant] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[CatalogCourse] (
        [Id] uniqueidentifier NOT NULL,
        [FacultyId] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_CatalogCourse] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Offering] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [TermId] uniqueidentifier NOT NULL,
        [OwnerMajorId] uniqueidentifier NULL,
        [LeadId] uniqueidentifier NOT NULL,
        [GroupCode] nvarchar(50) NOT NULL,
        [Audience] int NOT NULL,
        [VisibleUtc] datetimeoffset NULL,
        [PublishedUtc] datetimeoffset NULL,
        [Active] bit NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Offering] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[OfferingCohort] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [CohortId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_OfferingCohort] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[CoTeacher] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [InstructorId] uniqueidentifier NOT NULL,
        [CanGrade] bit NOT NULL,
        [CanPublish] bit NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_CoTeacher] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[CourseTemplate] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_CourseTemplate] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[TemplateVersion] (
        [Id] uniqueidentifier NOT NULL,
        [TemplateId] uniqueidentifier NOT NULL,
        [Number] int NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [Snapshot] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_TemplateVersion] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Chapter] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Position] int NOT NULL,
        [PublishedUtc] datetimeoffset NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Chapter] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[LessonSession] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [OpensUtc] datetimeoffset NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_LessonSession] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Lesson] (
        [Id] uniqueidentifier NOT NULL,
        [ChapterId] uniqueidentifier NOT NULL,
        [SessionId] uniqueidentifier NULL,
        [Title] nvarchar(180) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Position] int NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Lesson] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[LessonFile] (
        [Id] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [MediaId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_LessonFile] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Assessment] (
        [Id] uniqueidentifier NOT NULL,
        [ChapterId] uniqueidentifier NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Prompt] nvarchar(max) NOT NULL,
        [Rubric] nvarchar(max) NOT NULL,
        [DueUtc] datetimeoffset NULL,
        [CutoffUtc] datetimeoffset NULL,
        [MaxAttempts] int NOT NULL,
        [MaxScore] decimal(9,2) NOT NULL,
        [QuizSpec] nvarchar(max) NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_Assessment] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Enrollment] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [StudyRecordId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [ChangedUtc] datetimeoffset NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_Enrollment] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[EnrollmentEvent] (
        [Id] uniqueidentifier NOT NULL,
        [EnrollmentId] uniqueidentifier NOT NULL,
        [ActorId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [OccurredUtc] datetimeoffset NOT NULL,
        [Reason] nvarchar(500) NULL,
        CONSTRAINT [PK_EnrollmentEvent] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[LessonProgress] (
        [Id] uniqueidentifier NOT NULL,
        [EnrollmentId] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [CompletedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_LessonProgress] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Submission] (
        [Id] uniqueidentifier NOT NULL,
        [AssessmentId] uniqueidentifier NOT NULL,
        [EnrollmentId] uniqueidentifier NOT NULL,
        [Attempt] int NOT NULL,
        [SentUtc] datetimeoffset NOT NULL,
        [IsLate] bit NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [QuizAnswers] nvarchar(max) NULL,
        CONSTRAINT [PK_Submission] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[SubmissionFile] (
        [Id] uniqueidentifier NOT NULL,
        [SubmissionId] uniqueidentifier NOT NULL,
        [MediaId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_SubmissionFile] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[AssessmentGrade] (
        [Id] uniqueidentifier NOT NULL,
        [SubmissionId] uniqueidentifier NOT NULL,
        [GraderId] uniqueidentifier NULL,
        [Revision] int NOT NULL,
        [Score] decimal(9,2) NOT NULL,
        [Feedback] nvarchar(max) NOT NULL,
        [Published] bit NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AssessmentGrade] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[FinalGrade] (
        [Id] uniqueidentifier NOT NULL,
        [EnrollmentId] uniqueidentifier NOT NULL,
        [GraderId] uniqueidentifier NOT NULL,
        [Revision] int NOT NULL,
        [Score] decimal(9,2) NOT NULL,
        [Feedback] nvarchar(max) NOT NULL,
        [Published] bit NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_FinalGrade] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[CohortMessage] (
        [Id] uniqueidentifier NOT NULL,
        [CohortId] uniqueidentifier NOT NULL,
        [SenderId] uniqueidentifier NOT NULL,
        [RecipientId] uniqueidentifier NULL,
        [SentUtc] datetimeoffset NOT NULL,
        [Body] nvarchar(2000) NOT NULL,
        CONSTRAINT [PK_CohortMessage] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Reminder] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [EventId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(30) NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [DueUtc] datetimeoffset NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [ReadUtc] datetimeoffset NULL,
        [SmsState] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_Reminder] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[SmsSettings] (
        [Id] uniqueidentifier NOT NULL,
        [Provider] nvarchar(50) NOT NULL,
        [ProtectedKey] nvarchar(max) NOT NULL,
        [UpdatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_SmsSettings] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[Media] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [TargetId] uniqueidentifier NOT NULL,
        [Purpose] int NOT NULL,
        [Bytes] bigint NOT NULL,
        [Name] nvarchar(180) NOT NULL,
        [Extension] nvarchar(10) NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Media] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[UploadAttempt] (
        [Id] uniqueidentifier NOT NULL,
        [ActorId] uniqueidentifier NOT NULL,
        [TargetId] uniqueidentifier NOT NULL,
        [Purpose] int NOT NULL,
        [Name] nvarchar(180) NOT NULL,
        [Extension] nvarchar(10) NOT NULL,
        [ReportedBytes] bigint NOT NULL,
        [ReceivedBytes] bigint NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [UpdatedUtc] datetimeoffset NOT NULL,
        [State] int NOT NULL,
        [Code] nvarchar(80) NULL,
        [Ip] nvarchar(64) NULL,
        [Correlation] nvarchar(100) NULL,
        CONSTRAINT [PK_UploadAttempt] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE TABLE [lms].[OperationalEvent] (
        [Id] uniqueidentifier NOT NULL,
        [ActorId] uniqueidentifier NULL,
        [OccurredUtc] datetimeoffset NOT NULL,
        [Action] nvarchar(120) NOT NULL,
        [Outcome] nvarchar(40) NOT NULL,
        [ResourceId] uniqueidentifier NULL,
        [Ip] nvarchar(64) NULL,
        [Correlation] nvarchar(100) NULL,
        [HttpStatus] int NULL,
        CONSTRAINT [PK_OperationalEvent] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Faculty_Code] ON [lms].[Faculty] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Major_FacultyId_Code] ON [lms].[Major] ([FacultyId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Degree_Code] ON [lms].[Degree] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AcademicProgram_MajorId_DegreeId] ON [lms].[AcademicProgram] ([MajorId], [DegreeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_AcademicProgram_DegreeId] ON [lms].[AcademicProgram] ([DegreeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Cohort_ProgramId_Year_Season] ON [lms].[Cohort] ([ProgramId], [Year], [Season]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Term_Year_Season] ON [lms].[Term] ([Year], [Season]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_InstructorProfile_MajorId] ON [lms].[InstructorProfile] ([MajorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_InstructorProfile_AvatarId] ON [lms].[InstructorProfile] ([AvatarId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_StudentProfile_AvatarId] ON [lms].[StudentProfile] ([AvatarId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StudyRecord_StudentId] ON [lms].[StudyRecord] ([StudentId]) WHERE [EndedUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_StudyRecord_CohortId_EndedUtc] ON [lms].[StudyRecord] ([CohortId], [EndedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StudyRecord_CohortId_Number] ON [lms].[StudyRecord] ([CohortId], [Number]) WHERE [EndedUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AcademicGrant_UserId_FacultyId_MajorId] ON [lms].[AcademicGrant] ([UserId], [FacultyId], [MajorId]) WHERE [MajorId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AcademicGrant_UserId_FacultyId] ON [lms].[AcademicGrant] ([UserId], [FacultyId]) WHERE [MajorId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_AcademicGrant_FacultyId] ON [lms].[AcademicGrant] ([FacultyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_AcademicGrant_MajorId] ON [lms].[AcademicGrant] ([MajorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CatalogCourse_FacultyId_Code] ON [lms].[CatalogCourse] ([FacultyId], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Offering_TermId_CourseId_GroupCode] ON [lms].[Offering] ([TermId], [CourseId], [GroupCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Offering_LeadId_Active] ON [lms].[Offering] ([LeadId], [Active]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Offering_CourseId] ON [lms].[Offering] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Offering_OwnerMajorId] ON [lms].[Offering] ([OwnerMajorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_OfferingCohort_OfferingId_CohortId] ON [lms].[OfferingCohort] ([OfferingId], [CohortId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_OfferingCohort_CohortId] ON [lms].[OfferingCohort] ([CohortId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CoTeacher_OfferingId_InstructorId] ON [lms].[CoTeacher] ([OfferingId], [InstructorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_CoTeacher_InstructorId] ON [lms].[CoTeacher] ([InstructorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseTemplate_OwnerId_CourseId_Title] ON [lms].[CourseTemplate] ([OwnerId], [CourseId], [Title]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_CourseTemplate_CourseId] ON [lms].[CourseTemplate] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TemplateVersion_TemplateId_Number] ON [lms].[TemplateVersion] ([TemplateId], [Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Chapter_OfferingId_Position] ON [lms].[Chapter] ([OfferingId], [Position]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_LessonSession_OfferingId_OpensUtc] ON [lms].[LessonSession] ([OfferingId], [OpensUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Lesson_ChapterId_Position] ON [lms].[Lesson] ([ChapterId], [Position]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Lesson_SessionId] ON [lms].[Lesson] ([SessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LessonFile_LessonId_MediaId] ON [lms].[LessonFile] ([LessonId], [MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_LessonFile_MediaId] ON [lms].[LessonFile] ([MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Assessment_ChapterId] ON [lms].[Assessment] ([ChapterId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Enrollment_OfferingId_StudyRecordId] ON [lms].[Enrollment] ([OfferingId], [StudyRecordId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Enrollment_StudyRecordId_Status] ON [lms].[Enrollment] ([StudyRecordId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_EnrollmentEvent_EnrollmentId_OccurredUtc] ON [lms].[EnrollmentEvent] ([EnrollmentId], [OccurredUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_EnrollmentEvent_ActorId] ON [lms].[EnrollmentEvent] ([ActorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LessonProgress_EnrollmentId_LessonId] ON [lms].[LessonProgress] ([EnrollmentId], [LessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_LessonProgress_LessonId] ON [lms].[LessonProgress] ([LessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Submission_AssessmentId_EnrollmentId_Attempt] ON [lms].[Submission] ([AssessmentId], [EnrollmentId], [Attempt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Submission_EnrollmentId] ON [lms].[Submission] ([EnrollmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubmissionFile_SubmissionId_MediaId] ON [lms].[SubmissionFile] ([SubmissionId], [MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_SubmissionFile_MediaId] ON [lms].[SubmissionFile] ([MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AssessmentGrade_SubmissionId_Revision] ON [lms].[AssessmentGrade] ([SubmissionId], [Revision]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_AssessmentGrade_GraderId] ON [lms].[AssessmentGrade] ([GraderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinalGrade_EnrollmentId_Revision] ON [lms].[FinalGrade] ([EnrollmentId], [Revision]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_FinalGrade_GraderId] ON [lms].[FinalGrade] ([GraderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_CohortMessage_CohortId_SentUtc] ON [lms].[CohortMessage] ([CohortId], [SentUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_CohortMessage_SenderId] ON [lms].[CohortMessage] ([SenderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_CohortMessage_RecipientId] ON [lms].[CohortMessage] ([RecipientId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Reminder_UserId_Kind_EventId_DueUtc] ON [lms].[Reminder] ([UserId], [Kind], [EventId], [DueUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Reminder_UserId_CreatedUtc] ON [lms].[Reminder] ([UserId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Reminder_SmsState_CreatedUtc] ON [lms].[Reminder] ([SmsState], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Reminder_OfferingId] ON [lms].[Reminder] ([OfferingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_Media_OwnerId_Purpose_TargetId] ON [lms].[Media] ([OwnerId], [Purpose], [TargetId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_UploadAttempt_CreatedUtc] ON [lms].[UploadAttempt] ([CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_UploadAttempt_State_UpdatedUtc] ON [lms].[UploadAttempt] ([State], [UpdatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_UploadAttempt_ActorId] ON [lms].[UploadAttempt] ([ActorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_OperationalEvent_OccurredUtc] ON [lms].[OperationalEvent] ([OccurredUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    CREATE INDEX [IX_OperationalEvent_ActorId_OccurredUtc] ON [lms].[OperationalEvent] ([ActorId], [OccurredUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Major] ADD CONSTRAINT [FK_Major_Faculty_FacultyId] FOREIGN KEY ([FacultyId]) REFERENCES [lms].[Faculty] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AcademicProgram] ADD CONSTRAINT [FK_AcademicProgram_Major_MajorId] FOREIGN KEY ([MajorId]) REFERENCES [lms].[Major] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AcademicProgram] ADD CONSTRAINT [FK_AcademicProgram_Degree_DegreeId] FOREIGN KEY ([DegreeId]) REFERENCES [lms].[Degree] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Cohort] ADD CONSTRAINT [FK_Cohort_AcademicProgram_ProgramId] FOREIGN KEY ([ProgramId]) REFERENCES [lms].[AcademicProgram] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[InstructorProfile] ADD CONSTRAINT [FK_InstructorProfile_AspNetUsers_Id] FOREIGN KEY ([Id]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[InstructorProfile] ADD CONSTRAINT [FK_InstructorProfile_Major_MajorId] FOREIGN KEY ([MajorId]) REFERENCES [lms].[Major] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[InstructorProfile] ADD CONSTRAINT [FK_InstructorProfile_Media_AvatarId] FOREIGN KEY ([AvatarId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[StudentProfile] ADD CONSTRAINT [FK_StudentProfile_AspNetUsers_Id] FOREIGN KEY ([Id]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[StudentProfile] ADD CONSTRAINT [FK_StudentProfile_Media_AvatarId] FOREIGN KEY ([AvatarId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[StudyRecord] ADD CONSTRAINT [FK_StudyRecord_StudentProfile_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [lms].[StudentProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[StudyRecord] ADD CONSTRAINT [FK_StudyRecord_Cohort_CohortId] FOREIGN KEY ([CohortId]) REFERENCES [lms].[Cohort] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AcademicGrant] ADD CONSTRAINT [FK_AcademicGrant_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AcademicGrant] ADD CONSTRAINT [FK_AcademicGrant_Faculty_FacultyId] FOREIGN KEY ([FacultyId]) REFERENCES [lms].[Faculty] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AcademicGrant] ADD CONSTRAINT [FK_AcademicGrant_Major_MajorId] FOREIGN KEY ([MajorId]) REFERENCES [lms].[Major] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CatalogCourse] ADD CONSTRAINT [FK_CatalogCourse_Faculty_FacultyId] FOREIGN KEY ([FacultyId]) REFERENCES [lms].[Faculty] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD CONSTRAINT [FK_Offering_CatalogCourse_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [lms].[CatalogCourse] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD CONSTRAINT [FK_Offering_Term_TermId] FOREIGN KEY ([TermId]) REFERENCES [lms].[Term] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD CONSTRAINT [FK_Offering_Major_OwnerMajorId] FOREIGN KEY ([OwnerMajorId]) REFERENCES [lms].[Major] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD CONSTRAINT [FK_Offering_InstructorProfile_LeadId] FOREIGN KEY ([LeadId]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[OfferingCohort] ADD CONSTRAINT [FK_OfferingCohort_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[OfferingCohort] ADD CONSTRAINT [FK_OfferingCohort_Cohort_CohortId] FOREIGN KEY ([CohortId]) REFERENCES [lms].[Cohort] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CoTeacher] ADD CONSTRAINT [FK_CoTeacher_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CoTeacher] ADD CONSTRAINT [FK_CoTeacher_InstructorProfile_InstructorId] FOREIGN KEY ([InstructorId]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CourseTemplate] ADD CONSTRAINT [FK_CourseTemplate_InstructorProfile_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CourseTemplate] ADD CONSTRAINT [FK_CourseTemplate_CatalogCourse_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [lms].[CatalogCourse] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersion] ADD CONSTRAINT [FK_TemplateVersion_CourseTemplate_TemplateId] FOREIGN KEY ([TemplateId]) REFERENCES [lms].[CourseTemplate] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD CONSTRAINT [FK_Chapter_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[LessonSession] ADD CONSTRAINT [FK_LessonSession_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD CONSTRAINT [FK_Lesson_Chapter_ChapterId] FOREIGN KEY ([ChapterId]) REFERENCES [lms].[Chapter] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD CONSTRAINT [FK_Lesson_LessonSession_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [lms].[LessonSession] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[LessonFile] ADD CONSTRAINT [FK_LessonFile_Lesson_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [lms].[Lesson] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[LessonFile] ADD CONSTRAINT [FK_LessonFile_Media_MediaId] FOREIGN KEY ([MediaId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD CONSTRAINT [FK_Assessment_Chapter_ChapterId] FOREIGN KEY ([ChapterId]) REFERENCES [lms].[Chapter] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Enrollment] ADD CONSTRAINT [FK_Enrollment_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Enrollment] ADD CONSTRAINT [FK_Enrollment_StudyRecord_StudyRecordId] FOREIGN KEY ([StudyRecordId]) REFERENCES [lms].[StudyRecord] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[EnrollmentEvent] ADD CONSTRAINT [FK_EnrollmentEvent_Enrollment_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [lms].[Enrollment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[EnrollmentEvent] ADD CONSTRAINT [FK_EnrollmentEvent_AspNetUsers_ActorId] FOREIGN KEY ([ActorId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[LessonProgress] ADD CONSTRAINT [FK_LessonProgress_Enrollment_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [lms].[Enrollment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[LessonProgress] ADD CONSTRAINT [FK_LessonProgress_Lesson_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [lms].[Lesson] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Submission] ADD CONSTRAINT [FK_Submission_Assessment_AssessmentId] FOREIGN KEY ([AssessmentId]) REFERENCES [lms].[Assessment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Submission] ADD CONSTRAINT [FK_Submission_Enrollment_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [lms].[Enrollment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[SubmissionFile] ADD CONSTRAINT [FK_SubmissionFile_Submission_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [lms].[Submission] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[SubmissionFile] ADD CONSTRAINT [FK_SubmissionFile_Media_MediaId] FOREIGN KEY ([MediaId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AssessmentGrade] ADD CONSTRAINT [FK_AssessmentGrade_Submission_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [lms].[Submission] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[AssessmentGrade] ADD CONSTRAINT [FK_AssessmentGrade_AspNetUsers_GraderId] FOREIGN KEY ([GraderId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[FinalGrade] ADD CONSTRAINT [FK_FinalGrade_Enrollment_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [lms].[Enrollment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[FinalGrade] ADD CONSTRAINT [FK_FinalGrade_AspNetUsers_GraderId] FOREIGN KEY ([GraderId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CohortMessage] ADD CONSTRAINT [FK_CohortMessage_Cohort_CohortId] FOREIGN KEY ([CohortId]) REFERENCES [lms].[Cohort] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CohortMessage] ADD CONSTRAINT [FK_CohortMessage_StudentProfile_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [lms].[StudentProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[CohortMessage] ADD CONSTRAINT [FK_CohortMessage_StudentProfile_RecipientId] FOREIGN KEY ([RecipientId]) REFERENCES [lms].[StudentProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Reminder] ADD CONSTRAINT [FK_Reminder_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Reminder] ADD CONSTRAINT [FK_Reminder_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[Media] ADD CONSTRAINT [FK_Media_AspNetUsers_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    ALTER TABLE [lms].[UploadAttempt] ADD CONSTRAINT [FK_UploadAttempt_AspNetUsers_ActorId] FOREIGN KEY ([ActorId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203400_AddUniversityLms'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261121203400_AddUniversityLms', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[CourseTemplate] ADD [Description] nvarchar(180) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[CourseTemplate] ADD [UpdatedUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[CourseTemplate] ADD [Revision] uniqueidentifier NOT NULL DEFAULT (NEWID());
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersion] ADD [ChapterCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersion] ADD [LessonCount] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [VisibleFromUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [VisibleUntilUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [TemplateItemKey] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [VisibleFromUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [VisibleUntilUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [TemplateItemKey] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [Summary] nvarchar(250) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [CoverMediaId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[LessonFile] ADD [Position] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [LessonId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [OpensUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [TemplateItemKey] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD CONSTRAINT [AK_Lesson_ChapterId_Id] UNIQUE ([ChapterId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE TABLE [lms].[OfferingScheduleDraft] (
        [OfferingId] uniqueidentifier NOT NULL,
        [TemplateVersionId] uniqueidentifier NOT NULL,
        [OriginOfferingId] uniqueidentifier NULL,
        [ClassesStartDate] date NOT NULL,
        [Mode] int NOT NULL,
        [State] int NOT NULL,
        [OfferingRevision] uniqueidentifier NOT NULL,
        [AppliedOfferingRevision] uniqueidentifier NULL,
        [Revision] uniqueidentifier NOT NULL,
        [UpdatedBy] uniqueidentifier NOT NULL,
        [UpdatedUtc] datetimeoffset NOT NULL,
        [AppliedUtc] datetimeoffset NULL,
        [PublishedUtc] datetimeoffset NULL,
        [TermVersion] varchar(64) NOT NULL,
        [OriginVersion] varchar(64) NULL,
        [Payload] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_OfferingScheduleDraft] PRIMARY KEY ([OfferingId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE TABLE [lms].[TemplateVersionMedia] (
        [TemplateVersionId] uniqueidentifier NOT NULL,
        [MediaId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_TemplateVersionMedia] PRIMARY KEY ([TemplateVersionId], [MediaId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_CourseTemplate_OwnerId_Active_UpdatedUtc_Id] ON [lms].[CourseTemplate] ([OwnerId], [Active], [UpdatedUtc], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Chapter_OfferingId_TemplateItemKey] ON [lms].[Chapter] ([OfferingId], [TemplateItemKey]) WHERE [TemplateItemKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Lesson_ChapterId_TemplateItemKey] ON [lms].[Lesson] ([ChapterId], [TemplateItemKey]) WHERE [TemplateItemKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_Lesson_CoverMediaId] ON [lms].[Lesson] ([CoverMediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Assessment_ChapterId_TemplateItemKey] ON [lms].[Assessment] ([ChapterId], [TemplateItemKey]) WHERE [TemplateItemKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_Assessment_ChapterId_LessonId] ON [lms].[Assessment] ([ChapterId], [LessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_OfferingScheduleDraft_TemplateVersionId_State] ON [lms].[OfferingScheduleDraft] ([TemplateVersionId], [State]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_OfferingScheduleDraft_OriginOfferingId] ON [lms].[OfferingScheduleDraft] ([OriginOfferingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_OfferingScheduleDraft_UpdatedBy] ON [lms].[OfferingScheduleDraft] ([UpdatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    CREATE INDEX [IX_TemplateVersionMedia_MediaId] ON [lms].[TemplateVersionMedia] ([MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD CONSTRAINT [FK_Lesson_Media_CoverMediaId] FOREIGN KEY ([CoverMediaId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD CONSTRAINT [FK_Assessment_Lesson_ChapterId_LessonId] FOREIGN KEY ([ChapterId], [LessonId]) REFERENCES [lms].[Lesson] ([ChapterId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[OfferingScheduleDraft] ADD CONSTRAINT [FK_OfferingScheduleDraft_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[OfferingScheduleDraft] ADD CONSTRAINT [FK_OfferingScheduleDraft_TemplateVersion_TemplateVersionId] FOREIGN KEY ([TemplateVersionId]) REFERENCES [lms].[TemplateVersion] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[OfferingScheduleDraft] ADD CONSTRAINT [FK_OfferingScheduleDraft_Offering_OriginOfferingId] FOREIGN KEY ([OriginOfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[OfferingScheduleDraft] ADD CONSTRAINT [FK_OfferingScheduleDraft_InstructorProfile_UpdatedBy] FOREIGN KEY ([UpdatedBy]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersionMedia] ADD CONSTRAINT [FK_TemplateVersionMedia_TemplateVersion_TemplateVersionId] FOREIGN KEY ([TemplateVersionId]) REFERENCES [lms].[TemplateVersion] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersionMedia] ADD CONSTRAINT [FK_TemplateVersionMedia_Media_MediaId] FOREIGN KEY ([MediaId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    INSERT INTO [lms].[TemplateVersionMedia] ([TemplateVersionId], [MediaId])
    SELECT DISTINCT v.[Id], f.[Id]
      FROM [lms].[TemplateVersion] AS v
     CROSS APPLY OPENJSON(CASE WHEN ISJSON(v.[Snapshot]) = 1 THEN v.[Snapshot] ELSE N'{}' END, '$.Chapters')
                 WITH ([Lessons] nvarchar(max) '$.Lessons' AS JSON) AS chapter
     CROSS APPLY OPENJSON(chapter.[Lessons]) WITH ([Files] nvarchar(max) '$.MediaIds' AS JSON) AS lesson
     CROSS APPLY OPENJSON(lesson.[Files]) AS item
      JOIN [lms].[Media] AS f ON f.[Id] = TRY_CONVERT(uniqueidentifier, item.[value]) AND f.[Purpose] = 3
     WHERE NOT EXISTS (SELECT 1 FROM [lms].[TemplateVersionMedia] AS link
         WHERE link.[TemplateVersionId] = v.[Id] AND link.[MediaId] = f.[Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261125090000_AddLmsStudio'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261125090000_AddLmsStudio', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [NeedsAvailabilityReview] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [LegacyVisibleFromUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [OfferingId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [PublishedUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [VisibleUntilUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [LegacyOpensUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [ExtensionPenalty] decimal(9,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [TemplateVersionId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD [Revision] uniqueidentifier NOT NULL DEFAULT (NEWID());
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Submission] ADD [ScoreLimit] decimal(9,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Submission] ADD [RequestId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Submission] ADD [RequestHash] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    EXEC(N'
    UPDATE l
       SET LegacyVisibleFromUtc = l.VisibleFromUtc,
           VisibleFromUtc = CASE WHEN s.Id IS NOT NULL AND (l.VisibleFromUtc IS NULL OR s.OpensUtc > l.VisibleFromUtc)
                                 THEN s.OpensUtc ELSE l.VisibleFromUtc END,
           NeedsAvailabilityReview = CASE WHEN l.Active = 1 AND c.PublishedUtc IS NOT NULL AND s.Id IS NULL THEN 1 ELSE 0 END
      FROM lms.Lesson l
      JOIN lms.Chapter c ON c.Id = l.ChapterId
      LEFT JOIN lms.LessonSession s ON s.Id = l.SessionId AND s.OfferingId = c.OfferingId AND s.Active = 1;
    UPDATE a
       SET OfferingId = c.OfferingId,
           PublishedUtc = CASE WHEN c.Active = 1 THEN c.PublishedUtc ELSE NULL END,
           LegacyOpensUtc = a.OpensUtc,
           OpensUtc = CASE WHEN c.VisibleFromUtc IS NOT NULL AND (a.OpensUtc IS NULL OR c.VisibleFromUtc > a.OpensUtc)
                           THEN c.VisibleFromUtc ELSE a.OpensUtc END,
           VisibleUntilUtc = c.VisibleUntilUtc
      FROM lms.Assessment a JOIN lms.Chapter c ON c.Id = a.ChapterId;
    IF EXISTS (SELECT 1 FROM lms.Assessment WHERE OfferingId IS NULL)
        THROW 51001, N''An assessment has no valid source chapter.'', 1;
    IF EXISTS (SELECT 1 FROM lms.Submission s JOIN lms.Assessment a ON a.Id = s.AssessmentId
               JOIN lms.Enrollment e ON e.Id = s.EnrollmentId WHERE e.OfferingId <> a.OfferingId)
        THROW 51002, N''A submission and its assessment belong to different offerings. Review a backup before upgrading.'', 1;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Lesson] DROP CONSTRAINT [FK_Lesson_LessonSession_SessionId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] DROP CONSTRAINT [FK_Assessment_Chapter_ChapterId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] DROP CONSTRAINT [FK_Assessment_Lesson_ChapterId_LessonId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    DROP INDEX [IX_Lesson_SessionId] ON [lms].[Lesson];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    DROP INDEX [IX_Assessment_ChapterId] ON [lms].[Assessment];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    DROP INDEX [IX_Assessment_ChapterId_LessonId] ON [lms].[Assessment];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    DROP INDEX [IX_Assessment_ChapterId_TemplateItemKey] ON [lms].[Assessment];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[lms].[Assessment]') AND [c].[name] = N'ChapterId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [lms].[Assessment] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [lms].[Assessment] ALTER COLUMN [ChapterId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[lms].[Assessment]') AND [c].[name] = N'OfferingId');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [lms].[Assessment] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [lms].[Assessment] ALTER COLUMN [OfferingId] uniqueidentifier NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE TABLE [lms].[AssignmentTemplateVersion] (
        [Id] uniqueidentifier NOT NULL,
        [FamilyId] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [Number] int NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Prompt] nvarchar(max) NOT NULL,
        [Rubric] nvarchar(max) NOT NULL,
        [MaxAttempts] int NOT NULL,
        [MaxScore] decimal(9,2) NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AssignmentTemplateVersion] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE TABLE [lms].[AssignmentExtension] (
        [Id] uniqueidentifier NOT NULL,
        [AssessmentId] uniqueidentifier NOT NULL,
        [InstructorId] uniqueidentifier NOT NULL,
        [PreviousDeadlineUtc] datetimeoffset NOT NULL,
        [DeadlineUtc] datetimeoffset NOT NULL,
        [Penalty] decimal(9,2) NOT NULL,
        [RecordedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AssignmentExtension] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE TABLE [lms].[AssignmentCalendarReceipt] (
        [SubmissionId] uniqueidentifier NOT NULL,
        [InstructorId] uniqueidentifier NOT NULL,
        [Title] nvarchar(220) NOT NULL,
        [ReceivedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AssignmentCalendarReceipt] PRIMARY KEY ([SubmissionId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE TABLE [lms].[CourseDiscussionMessage] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [SenderId] uniqueidentifier NOT NULL,
        [ByInstructor] bit NOT NULL,
        [Text] nvarchar(2000) NOT NULL,
        [SentUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_CourseDiscussionMessage] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_Assessment_OfferingId_Active_DueUtc] ON [lms].[Assessment] ([OfferingId], [Active], [DueUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_Assessment_TemplateVersionId] ON [lms].[Assessment] ([TemplateVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Submission_AssessmentId_EnrollmentId_RequestId] ON [lms].[Submission] ([AssessmentId], [EnrollmentId], [RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AssignmentTemplateVersion_OwnerId_FamilyId_Number] ON [lms].[AssignmentTemplateVersion] ([OwnerId], [FamilyId], [Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_AssignmentTemplateVersion_OwnerId_CreatedUtc_Id] ON [lms].[AssignmentTemplateVersion] ([OwnerId], [CreatedUtc], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_AssignmentExtension_AssessmentId_RecordedUtc] ON [lms].[AssignmentExtension] ([AssessmentId], [RecordedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_AssignmentExtension_InstructorId] ON [lms].[AssignmentExtension] ([InstructorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_AssignmentCalendarReceipt_InstructorId_ReceivedUtc] ON [lms].[AssignmentCalendarReceipt] ([InstructorId], [ReceivedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_CourseDiscussionMessage_OfferingId_SentUtc_Id] ON [lms].[CourseDiscussionMessage] ([OfferingId], [SentUtc], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    CREATE INDEX [IX_CourseDiscussionMessage_SenderId_SentUtc] ON [lms].[CourseDiscussionMessage] ([SenderId], [SentUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD CONSTRAINT [FK_Assessment_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[Assessment] ADD CONSTRAINT [FK_Assessment_AssignmentTemplateVersion_TemplateVersionId] FOREIGN KEY ([TemplateVersionId]) REFERENCES [lms].[AssignmentTemplateVersion] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[AssignmentTemplateVersion] ADD CONSTRAINT [FK_AssignmentTemplateVersion_InstructorProfile_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[AssignmentExtension] ADD CONSTRAINT [FK_AssignmentExtension_Assessment_AssessmentId] FOREIGN KEY ([AssessmentId]) REFERENCES [lms].[Assessment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[AssignmentExtension] ADD CONSTRAINT [FK_AssignmentExtension_InstructorProfile_InstructorId] FOREIGN KEY ([InstructorId]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[AssignmentCalendarReceipt] ADD CONSTRAINT [FK_AssignmentCalendarReceipt_Submission_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [lms].[Submission] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[AssignmentCalendarReceipt] ADD CONSTRAINT [FK_AssignmentCalendarReceipt_InstructorProfile_InstructorId] FOREIGN KEY ([InstructorId]) REFERENCES [lms].[InstructorProfile] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[CourseDiscussionMessage] ADD CONSTRAINT [FK_CourseDiscussionMessage_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    ALTER TABLE [lms].[CourseDiscussionMessage] ADD CONSTRAINT [FK_CourseDiscussionMessage_AspNetUsers_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [AspNetUsers] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126093000_SeparateOfferingWorkspace'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126093000_SeparateOfferingWorkspace', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[CatalogCourse] ADD [MajorId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Major] ADD CONSTRAINT [AK_Major_FacultyId_Id] UNIQUE ([FacultyId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    EXEC(N'UPDATE c SET MajorId = x.OwnerMajorId
        FROM lms.CatalogCourse c
        CROSS APPLY (SELECT TOP (1) o.OwnerMajorId FROM lms.Offering o WHERE o.CourseId = c.Id AND o.Audience = 3 AND o.OwnerMajorId IS NOT NULL ORDER BY o.Id) x
        JOIN lms.Major j ON j.Id = x.OwnerMajorId AND j.FacultyId = c.FacultyId
        WHERE NOT EXISTS (SELECT 1 FROM lms.Offering o WHERE o.CourseId = c.Id AND (o.Audience <> 3 OR o.OwnerMajorId IS NULL OR o.OwnerMajorId <> x.OwnerMajorId));');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    DROP INDEX [IX_CatalogCourse_FacultyId_Code] ON [lms].[CatalogCourse];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CatalogCourse_FacultyId_Code] ON [lms].[CatalogCourse] ([FacultyId], [Code]) WHERE [MajorId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CatalogCourse_MajorId_Code] ON [lms].[CatalogCourse] ([MajorId], [Code]) WHERE [MajorId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE INDEX [IX_CatalogCourse_FacultyId_MajorId] ON [lms].[CatalogCourse] ([FacultyId], [MajorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[CatalogCourse] ADD CONSTRAINT [FK_CatalogCourse_Major_FacultyId_MajorId] FOREIGN KEY ([FacultyId], [MajorId]) REFERENCES [lms].[Major] ([FacultyId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [DraftIntroduction] nvarchar(320) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [PublishedIntroduction] nvarchar(320) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [CurriculumVersion] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [PublishedCurriculumToken] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [PublishedCurriculumScope] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [Summary] nvarchar(320) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [WorkspaceManaged] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [Retired] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [PendingBaseId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD [StableChapterId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[lms].[Lesson]') AND [c].[name] = N'Summary');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [lms].[Lesson] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [lms].[Lesson] ALTER COLUMN [Summary] nvarchar(320) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [StableLessonId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD [FeaturedMaterialKey] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[LessonProgress] ADD [ClearedUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    DROP INDEX [IX_Chapter_OfferingId_Position] ON [lms].[Chapter];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    DROP INDEX [IX_Chapter_OfferingId_TemplateItemKey] ON [lms].[Chapter];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Chapter_OfferingId_Position] ON [lms].[Chapter] ([OfferingId], [Position]) WHERE [PendingBaseId] IS NULL AND [Retired] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Chapter_OfferingId_TemplateItemKey] ON [lms].[Chapter] ([OfferingId], [TemplateItemKey]) WHERE [TemplateItemKey] IS NOT NULL AND [PendingBaseId] IS NULL AND [Retired] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE INDEX [IX_Chapter_OfferingId] ON [lms].[Chapter] ([OfferingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Chapter_PendingBaseId] ON [lms].[Chapter] ([PendingBaseId]) WHERE [PendingBaseId] IS NOT NULL AND [Retired] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE INDEX [IX_Lesson_StableLessonId] ON [lms].[Lesson] ([StableLessonId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Chapter] ADD CONSTRAINT [FK_Chapter_Chapter_PendingBaseId] FOREIGN KEY ([PendingBaseId]) REFERENCES [lms].[Chapter] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[Lesson] ADD CONSTRAINT [FK_Lesson_Lesson_StableLessonId] FOREIGN KEY ([StableLessonId]) REFERENCES [lms].[Lesson] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE TABLE [lms].[LearningMaterial] (
        [Id] uniqueidentifier NOT NULL,
        [Key] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [Position] int NOT NULL,
        [Kind] int NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [Description] nvarchar(450) NULL,
        [Body] nvarchar(max) NULL,
        [Alt] nvarchar(250) NULL,
        [MediaId] uniqueidentifier NULL,
        [CoverId] uniqueidentifier NULL,
        [Removed] bit NOT NULL,
        CONSTRAINT [PK_LearningMaterial] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LearningMaterial_LessonId_Key] ON [lms].[LearningMaterial] ([LessonId], [Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE INDEX [IX_LearningMaterial_LessonId_Position_Id] ON [lms].[LearningMaterial] ([LessonId], [Position], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE INDEX [IX_LearningMaterial_MediaId] ON [lms].[LearningMaterial] ([MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    CREATE INDEX [IX_LearningMaterial_CoverId] ON [lms].[LearningMaterial] ([CoverId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[LearningMaterial] ADD CONSTRAINT [FK_LearningMaterial_Lesson_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [lms].[Lesson] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[LearningMaterial] ADD CONSTRAINT [FK_LearningMaterial_Media_MediaId] FOREIGN KEY ([MediaId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    ALTER TABLE [lms].[LearningMaterial] ADD CONSTRAINT [FK_LearningMaterial_Media_CoverId] FOREIGN KEY ([CoverId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126183000_LearningCurriculumAndMajorCourses'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126183000_LearningCurriculumAndMajorCourses', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204090000_AddLmsUploadPolicyAndPromptFiles'
)
BEGIN
    CREATE TABLE [lms].[UploadPolicySetting] (
        [Id] uniqueidentifier NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        [ContentFileBytes] bigint NOT NULL,
        [PromptCount] int NOT NULL,
        [PromptFileBytes] bigint NOT NULL,
        [PromptTotalBytes] bigint NOT NULL,
        [SubmissionCount] int NOT NULL,
        [SubmissionFileBytes] bigint NOT NULL,
        [SubmissionTotalBytes] bigint NOT NULL,
        CONSTRAINT [PK_UploadPolicySetting] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204090000_AddLmsUploadPolicyAndPromptFiles'
)
BEGIN
    CREATE TABLE [lms].[AssignmentPromptFile] (
        [AssessmentId] uniqueidentifier NOT NULL,
        [MediaId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AssignmentPromptFile] PRIMARY KEY ([AssessmentId], [MediaId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204090000_AddLmsUploadPolicyAndPromptFiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AssignmentPromptFile_MediaId] ON [lms].[AssignmentPromptFile] ([MediaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204090000_AddLmsUploadPolicyAndPromptFiles'
)
BEGIN
    ALTER TABLE [lms].[AssignmentPromptFile] ADD CONSTRAINT [FK_AssignmentPromptFile_Assessment_AssessmentId] FOREIGN KEY ([AssessmentId]) REFERENCES [lms].[Assessment] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204090000_AddLmsUploadPolicyAndPromptFiles'
)
BEGIN
    ALTER TABLE [lms].[AssignmentPromptFile] ADD CONSTRAINT [FK_AssignmentPromptFile_Media_MediaId] FOREIGN KEY ([MediaId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204090000_AddLmsUploadPolicyAndPromptFiles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204090000_AddLmsUploadPolicyAndPromptFiles', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersion] ADD [Edition] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[TemplateVersion] ADD [DisplayTitle] nvarchar(180) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    EXEC (N'UPDATE [v] SET [DisplayTitle] = [old].[Title]
    FROM [lms].[TemplateVersion] AS [v]
    CROSS APPLY (VALUES (CASE WHEN ISJSON([v].[Snapshot]) = 1 THEN [v].[Snapshot] ELSE N''{}'' END)) AS [doc]([SafeJson])
    CROSS APPLY (VALUES (JSON_VALUE([doc].[SafeJson], ''$.Title''))) AS [old]([Title])
    WHERE JSON_VALUE([doc].[SafeJson], ''$.Format'') = N''2'' AND DATALENGTH([old].[Title]) BETWEEN 2 AND 360;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TemplateVersion_TemplateId_Number_Edition] ON [lms].[TemplateVersion] ([TemplateId], [Number], [Edition]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    DROP INDEX [IX_TemplateVersion_TemplateId_Number] ON [lms].[TemplateVersion];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [TitleCardColor] nvarchar(7) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [TitleCardImageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD [RestoredTemplateVersionId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    CREATE INDEX [IX_Offering_TitleCardImageId] ON [lms].[Offering] ([TitleCardImageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    CREATE INDEX [IX_Offering_RestoredTemplateVersionId] ON [lms].[Offering] ([RestoredTemplateVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD CONSTRAINT [FK_Offering_Media_TitleCardImageId] FOREIGN KEY ([TitleCardImageId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    ALTER TABLE [lms].[Offering] ADD CONSTRAINT [FK_Offering_TemplateVersion_RestoredTemplateVersionId] FOREIGN KEY ([RestoredTemplateVersionId]) REFERENCES [lms].[TemplateVersion] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205180000_AddOfferingTitleStyleAndTemplateEditions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205180000_AddOfferingTitleStyleAndTemplateEditions', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    CREATE TABLE [lms].[OnlineClassSettings] (
        [Id] int NOT NULL,
        [Url] nvarchar(360) NOT NULL,
        [ProtectedSecret] nvarchar(2000) NOT NULL,
        [Capacity] int NOT NULL,
        [RetentionDays] int NOT NULL,
        CONSTRAINT [PK_OnlineClassSettings] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    CREATE TABLE [lms].[OnlineClass] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [RequestedBy] uniqueidentifier NOT NULL,
        [ClassName] nvarchar(500) NOT NULL,
        [TeacherName] nvarchar(200) NOT NULL,
        [ServerUrl] nvarchar(360) NOT NULL,
        [Reserved] int NOT NULL,
        [Present] int NOT NULL,
        [Attendees] nvarchar(max) NOT NULL,
        [TeacherPresent] bit NOT NULL,
        [EndRequested] bit NOT NULL,
        [RemoteSeen] bit NOT NULL,
        [RecordingEnabled] bit NOT NULL,
        [Cancelled] bit NOT NULL,
        [RequestedUtc] datetimeoffset NOT NULL,
        [StartedUtc] datetimeoffset NULL,
        [EndedUtc] datetimeoffset NULL,
        [ObservedUtc] datetimeoffset NULL,
        [NextRecordingCheckUtc] datetimeoffset NULL,
        [RecordingUrl] nvarchar(2000) NULL,
        CONSTRAINT [PK_OnlineClass] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OnlineClass_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]),
        CONSTRAINT [FK_OnlineClass_AspNetUsers_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [AspNetUsers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OnlineClass_OfferingId] ON [lms].[OnlineClass] ([OfferingId]) WHERE [EndedUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    CREATE INDEX [IX_OnlineClass_OfferingId_RequestedUtc] ON [lms].[OnlineClass] ([OfferingId], [RequestedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    CREATE INDEX [IX_OnlineClass_RequestedBy] ON [lms].[OnlineClass] ([RequestedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    CREATE INDEX [IX_OnlineClass_EndedUtc_RequestedUtc] ON [lms].[OnlineClass] ([EndedUtc], [RequestedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    CREATE INDEX [IX_OnlineClass_NextRecordingCheckUtc] ON [lms].[OnlineClass] ([NextRecordingCheckUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206070000_AddOnlineClasses'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206070000_AddOnlineClasses', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206090000_AddCourseSyllabusVersions'
)
BEGIN
    CREATE TABLE [lms].[CourseSyllabusVersion] (
        [Id] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [Number] int NOT NULL,
        [SourceUploadId] uniqueidentifier NOT NULL,
        [SchemaVersion] int NOT NULL,
        [DocumentJson] nvarchar(max) NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [CreatedBy] uniqueidentifier NOT NULL,
        [PublishedUtc] datetimeoffset NULL,
        [PublishedBy] uniqueidentifier NULL,
        CONSTRAINT [PK_CourseSyllabusVersion] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseSyllabusVersion_CatalogCourse_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [lms].[CatalogCourse] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206090000_AddCourseSyllabusVersions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseSyllabusVersion_CourseId_Number] ON [lms].[CourseSyllabusVersion] ([CourseId], [Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206090000_AddCourseSyllabusVersions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CourseSyllabusVersion_CourseId_SourceUploadId] ON [lms].[CourseSyllabusVersion] ([CourseId], [SourceUploadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206090000_AddCourseSyllabusVersions'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_CourseSyllabusVersion_CourseId_PublishedUtc_Number] ON [lms].[CourseSyllabusVersion] ([CourseId], [PublishedUtc], [Number]) WHERE [PublishedUtc] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206090000_AddCourseSyllabusVersions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206090000_AddCourseSyllabusVersions', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208100000_AddStudentDashboard'
)
BEGIN
    CREATE TABLE [lms].[UniversityDashboardSettings] (
        [Id] int NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [LogoPng] varbinary(max) NULL,
        CONSTRAINT [PK_UniversityDashboardSettings] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208100000_AddStudentDashboard'
)
BEGIN
    CREATE TABLE [lms].[StudentDashboardSeen] (
        [UserId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(24) NOT NULL,
        [ItemId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_StudentDashboardSeen] PRIMARY KEY ([UserId], [Kind], [ItemId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208100000_AddStudentDashboard'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208100000_AddStudentDashboard', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209143000_AddAssignmentVoice'
)
BEGIN
    ALTER TABLE [lms].[AssessmentGrade] ADD [VoiceId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209143000_AddAssignmentVoice'
)
BEGIN
    CREATE INDEX [IX_AssessmentGrade_VoiceId] ON [lms].[AssessmentGrade] ([VoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209143000_AddAssignmentVoice'
)
BEGIN
    ALTER TABLE [lms].[AssessmentGrade] ADD CONSTRAINT [FK_AssessmentGrade_Media_VoiceId] FOREIGN KEY ([VoiceId]) REFERENCES [lms].[Media] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209143000_AddAssignmentVoice'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209143000_AddAssignmentVoice', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210220000_AddAiAdminSettings'
)
BEGIN
    CREATE TABLE [lms].[AiProviderSetting] (
        [Id] int NOT NULL,
        [Enabled] bit NOT NULL,
        [ProtectedApiKey] nvarchar(4000) NOT NULL,
        [Model] nvarchar(160) NOT NULL,
        [SystemPrompt] nvarchar(2000) NOT NULL,
        [MaxOutputTokens] int NOT NULL,
        [TokenLimitField] nvarchar(32) NOT NULL,
        [TimeoutSeconds] int NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        [UpdatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AiProviderSetting] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210220000_AddAiAdminSettings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210220000_AddAiAdminSettings', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211120000_AddTeacherAiSuggestions'
)
BEGIN
    ALTER TABLE [lms].[AiProviderSetting] ADD [TeacherSuggestionsEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211120000_AddTeacherAiSuggestions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261211120000_AddTeacherAiSuggestions', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[LearningMaterial] ADD [SubtitleFa] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[LearningMaterial] ADD [SubtitleEn] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[LearningMaterial] ADD [InlineImageId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[CourseDiscussionMessage] ADD [PrivateStudentId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[CourseDiscussionMessage] ADD [VoiceId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[CourseDiscussionMessage] ADD [ReplyToId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    ALTER TABLE [lms].[CourseDiscussionMessage] ADD [ClipJson] nvarchar(1500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    CREATE TABLE [lms].[VideoReminder] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [LessonId] uniqueidentifier NOT NULL,
        [MaterialKey] uniqueidentifier NOT NULL,
        [FileId] uniqueidentifier NOT NULL,
        [StartSecond] int NOT NULL,
        [EndSecond] int NOT NULL,
        [Note] nvarchar(1000) NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_VideoReminder] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    CREATE INDEX [IX_VideoReminder_OwnerId_OfferingId_CreatedUtc] ON [lms].[VideoReminder] ([OwnerId], [OfferingId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CourseDiscussionMessage_VoiceId] ON [lms].[CourseDiscussionMessage] ([VoiceId]) WHERE [VoiceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    CREATE INDEX [IX_LearningMaterial_InlineImageId] ON [lms].[LearningMaterial] ([InlineImageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211160000_AddStudyMediaAndDiscussion'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261211160000_AddStudyMediaAndDiscussion', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    CREATE TABLE [lms].[ExamBankQuestion] (
        [Id] uniqueidentifier NOT NULL,
        [TeacherId] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [Position] int NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        [ProtectedBody] varbinary(max) NOT NULL,
        [ProtectedAnswer] varbinary(max) NOT NULL,
        CONSTRAINT [PK_ExamBankQuestion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ExamBankQuestion_Position] CHECK ([Position] > 0),
        CONSTRAINT [FK_ExamBankQuestion_AspNetUsers_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_ExamBankQuestion_CatalogCourse_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [lms].[CatalogCourse] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    CREATE TABLE [lms].[ExamStaffGrant] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [FacultyId] uniqueidentifier NOT NULL,
        [Role] int NOT NULL,
        [Active] bit NOT NULL,
        CONSTRAINT [PK_ExamStaffGrant] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ExamStaffGrant_Role] CHECK ([Role] IN (1, 2)),
        CONSTRAINT [FK_ExamStaffGrant_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_ExamStaffGrant_Faculty_FacultyId] FOREIGN KEY ([FacultyId]) REFERENCES [lms].[Faculty] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    CREATE INDEX [IX_ExamBankQuestion_CourseId] ON [lms].[ExamBankQuestion] ([CourseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    CREATE INDEX [IX_ExamBankQuestion_TeacherId_CourseId_Position_Id] ON [lms].[ExamBankQuestion] ([TeacherId], [CourseId], [Position], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    CREATE INDEX [IX_ExamStaffGrant_FacultyId] ON [lms].[ExamStaffGrant] ([FacultyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExamStaffGrant_UserId_FacultyId_Role] ON [lms].[ExamStaffGrant] ([UserId], [FacultyId], [Role]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217100000_AddExamBankFoundation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217100000_AddExamBankFoundation', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE TABLE [lms].[ExamDesignDraft] (
        [Id] uniqueidentifier NOT NULL,
        [OfferingId] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [Mode] int NOT NULL,
        [State] int NOT NULL,
        [Held] int NOT NULL,
        [QuestionApproved] bit NOT NULL,
        [RosterApproved] bit NOT NULL,
        [Deferred] bit NOT NULL,
        [Count] int NOT NULL,
        [RosterCount] int NOT NULL,
        [Title] nvarchar(180) NOT NULL,
        [StartsUtc] datetimeoffset NULL,
        [LastStartUtc] datetimeoffset NULL,
        [Body] varbinary(max) NOT NULL,
        [Answer] varbinary(max) NOT NULL,
        [Roster] varbinary(max) NULL,
        [Trail] varbinary(max) NULL,
        CONSTRAINT [PK_ExamDesignDraft] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ExamDesignDraft_Offering_OfferingId] FOREIGN KEY ([OfferingId]) REFERENCES [lms].[Offering] ([Id]),
        CONSTRAINT [FK_ExamDesignDraft_CatalogCourse_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [lms].[CatalogCourse] ([Id]),
        CONSTRAINT [FK_ExamDesignDraft_AspNetUsers_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [AspNetUsers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignDraft_OfferingId_OwnerId_CreatedUtc] ON [lms].[ExamDesignDraft] ([OfferingId], [OwnerId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignDraft_CourseId_OwnerId_CreatedUtc] ON [lms].[ExamDesignDraft] ([CourseId], [OwnerId], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignDraft_OwnerId] ON [lms].[ExamDesignDraft] ([OwnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignDraft_OfferingId_State_StartsUtc] ON [lms].[ExamDesignDraft] ([OfferingId], [State], [StartsUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE TABLE [lms].[ExamDesignBankItem] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [CourseId] uniqueidentifier NOT NULL,
        [OriginExamId] uniqueidentifier NULL,
        [Level] int NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        [Body] varbinary(max) NOT NULL,
        [Answer] varbinary(max) NOT NULL,
        CONSTRAINT [PK_ExamDesignBankItem] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ExamDesignBankItem_CatalogCourse_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [lms].[CatalogCourse] ([Id]),
        CONSTRAINT [FK_ExamDesignBankItem_AspNetUsers_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [AspNetUsers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignBankItem_CourseId_OwnerId_Level_CreatedUtc] ON [lms].[ExamDesignBankItem] ([CourseId], [OwnerId], [Level], [CreatedUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignBankItem_OwnerId] ON [lms].[ExamDesignBankItem] ([OwnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE TABLE [lms].[ExamDesignGrant] (
        [UserId] uniqueidentifier NOT NULL,
        [FacultyId] uniqueidentifier NOT NULL,
        [Role] int NOT NULL,
        CONSTRAINT [PK_ExamDesignGrant] PRIMARY KEY ([UserId], [FacultyId], [Role]),
        CONSTRAINT [FK_ExamDesignGrant_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_ExamDesignGrant_Faculty_FacultyId] FOREIGN KEY ([FacultyId]) REFERENCES [lms].[Faculty] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignGrant_FacultyId] ON [lms].[ExamDesignGrant] ([FacultyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE TABLE [lms].[ExamDesignAttempt] (
        [ExamId] uniqueidentifier NOT NULL,
        [StudentId] uniqueidentifier NOT NULL,
        [Revision] uniqueidentifier NOT NULL,
        [DeadlineUtc] datetimeoffset NOT NULL,
        [ActiveSinceUtc] datetimeoffset NOT NULL,
        [SubmittedUtc] datetimeoffset NULL,
        [Current] int NOT NULL,
        [Response] varbinary(max) NOT NULL,
        CONSTRAINT [PK_ExamDesignAttempt] PRIMARY KEY ([ExamId], [StudentId]),
        CONSTRAINT [FK_ExamDesignAttempt_ExamDesignDraft_ExamId] FOREIGN KEY ([ExamId]) REFERENCES [lms].[ExamDesignDraft] ([Id]),
        CONSTRAINT [FK_ExamDesignAttempt_AspNetUsers_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [AspNetUsers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    CREATE INDEX [IX_ExamDesignAttempt_StudentId] ON [lms].[ExamDesignAttempt] ([StudentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217113000_AddLmsExamDesigner'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217113000_AddLmsExamDesigner', N'10.0.12');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignDraft] ADD [ResultsCloseUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignDraft] ADD [ResultsPublishedUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignDraft] ADD [AutoPublishResults] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignAttempt] ADD [ResultScore] decimal(9,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignAttempt] ADD [AppealText] nvarchar(1500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignAttempt] ADD [AppealedUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignAttempt] ADD [AppealReply] nvarchar(1500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    ALTER TABLE [lms].[ExamDesignAttempt] ADD [AppealAnsweredUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222150000_AddOnlineExamResults', N'10.0.12');
END;

COMMIT;
GO

