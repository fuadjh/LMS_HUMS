-- Read-only. Run via the approved API SQL target; no changes to history.
SELECT CONVERT(nvarchar(128),SERVERPROPERTY('ServerName')) AS ServerName, DB_NAME() AS DatabaseName;
SELECT COL_LENGTH(N'lms.LearningMaterial',N'InlineImageId') AS ExistingStudyColumn,
       OBJECT_ID(N'lms.ExamBankQuestion',N'U') AS HistoricalBank,
       OBJECT_ID(N'lms.ExamStaffGrant',N'U') AS HistoricalGrant,
       OBJECT_ID(N'lms.ExamDesignDraft',N'U') AS NewExamTable,
       COL_LENGTH(N'lms.ExamDesignDraft',N'Answer') AS ProtectedAnswerBytes,
       OBJECT_ID(N'lms.ExamDesignBankItem',N'U') AS NewBank,
       OBJECT_ID(N'lms.ExamDesignGrant',N'U') AS NewGrant,
       OBJECT_ID(N'lms.ExamDesignAttempt',N'U') AS NewAttempt,
       COL_LENGTH(N'lms.ExamDesignDraft',N'ResultsPublishedUtc') AS ResultPublication,
       COL_LENGTH(N'lms.ExamDesignAttempt',N'AppealedUtc') AS ResultAppeal;
SELECT MigrationId FROM dbo.__EFMigrationsHistory
WHERE MigrationId IN (N'20261211160000_AddStudyMediaAndDiscussion', N'20261217100000_AddExamBankFoundation', N'20261217113000_AddLmsExamDesigner', N'20261222150000_AddOnlineExamResults')
ORDER BY MigrationId;
