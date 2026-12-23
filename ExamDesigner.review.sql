-- Review only; prefer generating a deployment script from the verified source and target.
﻿BEGIN TRANSACTION;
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


SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261222150000_AddOnlineExamResults')
BEGIN
    ALTER TABLE [lms].[ExamDesignDraft] ADD [ResultsCloseUtc] datetimeoffset NULL,
        [ResultsPublishedUtc] datetimeoffset NULL, [AutoPublishResults] bit NOT NULL DEFAULT 0;
    ALTER TABLE [lms].[ExamDesignAttempt] ADD [ResultScore] decimal(9,2) NULL, [AppealText] nvarchar(1500) NULL,
        [AppealedUtc] datetimeoffset NULL, [AppealReply] nvarchar(1500) NULL, [AppealAnsweredUtc] datetimeoffset NULL;
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222150000_AddOnlineExamResults', N'10.0.12');
END;
COMMIT;
GO
