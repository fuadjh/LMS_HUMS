-- Read-only. Run against the same SQL instance/database used by the API.
SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) AS ServerName, DB_NAME() AS DatabaseName;
SELECT MigrationId FROM dbo.__EFMigrationsHistory
WHERE MigrationId IN (N'20261211160000_AddStudyMediaAndDiscussion',N'20261217100000_AddExamBankFoundation')
ORDER BY MigrationId;
SELECT COL_LENGTH(N'lms.LearningMaterial',N'InlineImageId') AS ExistingInlineImage,
       OBJECT_ID(N'lms.ExamBankQuestion', N'U') AS QuestionTable,
       OBJECT_ID(N'lms.ExamStaffGrant', N'U') AS ExamRolesTable,
       COL_LENGTH(N'lms.ExamBankQuestion',N'ProtectedBody') AS BodyBytes,
       COL_LENGTH(N'lms.ExamBankQuestion',N'ProtectedAnswer') AS AnswerBytes;
