BEGIN TRANSACTION;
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

CREATE INDEX [IX_ExamBankQuestion_CourseId] ON [lms].[ExamBankQuestion] ([CourseId]);

CREATE INDEX [IX_ExamBankQuestion_TeacherId_CourseId_Position_Id] ON [lms].[ExamBankQuestion] ([TeacherId], [CourseId], [Position], [Id]);

CREATE INDEX [IX_ExamStaffGrant_FacultyId] ON [lms].[ExamStaffGrant] ([FacultyId]);

CREATE UNIQUE INDEX [IX_ExamStaffGrant_UserId_FacultyId_Role] ON [lms].[ExamStaffGrant] ([UserId], [FacultyId], [Role]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261217100000_AddExamBankFoundation', N'10.0.12');

COMMIT;
GO

