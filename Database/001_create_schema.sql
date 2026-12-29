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
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [FeatureFlags] (
        [Id] int NOT NULL IDENTITY,
        [FeatureName] nvarchar(100) NOT NULL,
        [IsEnabled] bit NOT NULL,
        [Description] nvarchar(500) NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_FeatureFlags] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [Hosts] (
        [Id] int NOT NULL IDENTITY,
        [FullName] nvarchar(150) NOT NULL,
        [Department] nvarchar(100) NOT NULL,
        [Email] nvarchar(254) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Hosts] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [Purposes] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Purposes] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [Username] nvarchar(100) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [RoleId] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Users_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [Visitors] (
        [Id] int NOT NULL IDENTITY,
        [VisitorName] nvarchar(100) NOT NULL,
        [CompanyName] nvarchar(150) NOT NULL,
        [MobileNumber] nvarchar(20) NOT NULL,
        [Email] nvarchar(254) NOT NULL,
        [VisitDateTimeUtc] datetime2 NOT NULL,
        [HostId] int NOT NULL,
        [PurposeId] int NOT NULL,
        [Remarks] nvarchar(500) NULL,
        [Status] nvarchar(20) NOT NULL,
        [CreatedByUserId] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedByUserId] int NULL,
        [UpdatedAtUtc] datetime2 NULL,
        [IdempotencyKey] nvarchar(64) NULL,
        CONSTRAINT [PK_Visitors] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Visitors_Status] CHECK ([Status] IN ('Scheduled','Completed','Cancelled')),
        CONSTRAINT [FK_Visitors_Hosts_HostId] FOREIGN KEY ([HostId]) REFERENCES [Hosts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Visitors_Purposes_PurposeId] FOREIGN KEY ([PurposeId]) REFERENCES [Purposes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Visitors_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Visitors_Users_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditEvents] (
        [Id] uniqueidentifier NOT NULL,
        [EventType] nvarchar(50) NOT NULL,
        [VisitorId] int NOT NULL,
        [ActorUserId] int NULL,
        [CorrelationId] nvarchar(64) NOT NULL,
        [OccurredAtUtc] datetime2 NOT NULL,
        [PublishedAtUtc] datetime2 NULL,
        [ProcessedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_AuditEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AuditEvents_Visitors_VisitorId] FOREIGN KEY ([VisitorId]) REFERENCES [Visitors] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'FeatureName', N'IsEnabled', N'UpdatedAtUtc') AND [object_id] = OBJECT_ID(N'[FeatureFlags]'))
        SET IDENTITY_INSERT [FeatureFlags] ON;
    EXEC(N'INSERT INTO [FeatureFlags] ([Id], [Description], [FeatureName], [IsEnabled], [UpdatedAtUtc])
    VALUES (1, N''Shows the Export CSV button on the visitor list and enables GET /api/visitors/export.'', N''VisitorCsvExport'', CAST(0 AS bit), ''2025-01-01T00:00:00.0000000Z'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'FeatureName', N'IsEnabled', N'UpdatedAtUtc') AND [object_id] = OBJECT_ID(N'[FeatureFlags]'))
        SET IDENTITY_INSERT [FeatureFlags] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Department', N'Email', N'FullName', N'IsActive') AND [object_id] = OBJECT_ID(N'[Hosts]'))
        SET IDENTITY_INSERT [Hosts] ON;
    EXEC(N'INSERT INTO [Hosts] ([Id], [Department], [Email], [FullName], [IsActive])
    VALUES (1, N''Engineering'', N''aarav.sharma@example.com'', N''Aarav Sharma'', CAST(1 AS bit)),
    (2, N''Human Resources'', N''priya.nair@example.com'', N''Priya Nair'', CAST(1 AS bit)),
    (3, N''Finance'', N''rohan.mehta@example.com'', N''Rohan Mehta'', CAST(1 AS bit)),
    (4, N''Sales'', N''sneha.iyer@example.com'', N''Sneha Iyer'', CAST(1 AS bit)),
    (5, N''Operations'', N''vikram.singh@example.com'', N''Vikram Singh'', CAST(1 AS bit)),
    (6, N''Legal'', N''anita.desai@example.com'', N''Anita Desai'', CAST(1 AS bit)),
    (7, N''Engineering'', N''karthik.rao@example.com'', N''Karthik Rao'', CAST(1 AS bit)),
    (8, N''Marketing'', N''meera.joshi@example.com'', N''Meera Joshi'', CAST(1 AS bit)),
    (9, N''IT Support'', N''sanjay.kulkarni@example.com'', N''Sanjay Kulkarni'', CAST(1 AS bit)),
    (10, N''Facilities'', N''divya.menon@example.com'', N''Divya Menon'', CAST(1 AS bit)),
    (11, N''Procurement'', N''arjun.patel@example.com'', N''Arjun Patel'', CAST(1 AS bit)),
    (12, N''Executive Office'', N''neha.kapoor@example.com'', N''Neha Kapoor'', CAST(1 AS bit))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Department', N'Email', N'FullName', N'IsActive') AND [object_id] = OBJECT_ID(N'[Hosts]'))
        SET IDENTITY_INSERT [Hosts] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'IsActive', N'Name', N'SortOrder') AND [object_id] = OBJECT_ID(N'[Purposes]'))
        SET IDENTITY_INSERT [Purposes] ON;
    EXEC(N'INSERT INTO [Purposes] ([Id], [IsActive], [Name], [SortOrder])
    VALUES (1, CAST(1 AS bit), N''Business Meeting'', 1),
    (2, CAST(1 AS bit), N''Interview'', 2),
    (3, CAST(1 AS bit), N''Delivery'', 3),
    (4, CAST(1 AS bit), N''Maintenance / Service'', 4),
    (5, CAST(1 AS bit), N''Training'', 5),
    (6, CAST(1 AS bit), N''Personal Visit'', 6)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'IsActive', N'Name', N'SortOrder') AND [object_id] = OBJECT_ID(N'[Purposes]'))
        SET IDENTITY_INSERT [Purposes] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] ON;
    EXEC(N'INSERT INTO [Roles] ([Id], [Name])
    VALUES (1, N''Admin''),
    (2, N''User'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_CorrelationId] ON [AuditEvents] ([CorrelationId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_VisitorId] ON [AuditEvents] ([VisitorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FeatureFlags_FeatureName] ON [FeatureFlags] ([FeatureName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Hosts_FullName] ON [Hosts] ([FullName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Purposes_Name] ON [Purposes] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Name] ON [Roles] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Users_RoleId] ON [Users] ([RoleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Username] ON [Users] ([Username]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_CompanyName] ON [Visitors] ([CompanyName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_CreatedByUserId] ON [Visitors] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_HostId] ON [Visitors] ([HostId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Visitors_IdempotencyKey] ON [Visitors] ([IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_PurposeId] ON [Visitors] ([PurposeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_UpdatedByUserId] ON [Visitors] ([UpdatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_VisitDateTimeUtc] ON [Visitors] ([VisitDateTimeUtc]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Visitors_VisitorName] ON [Visitors] ([VisitorName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224102037_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224102037_InitialCreate', N'8.0.11');
END;
GO

COMMIT;
GO

