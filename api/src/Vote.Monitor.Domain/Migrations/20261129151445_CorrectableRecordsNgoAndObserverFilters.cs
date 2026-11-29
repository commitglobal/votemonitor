using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vote.Monitor.Domain.Migrations
{
    /// <inheritdoc />
    public partial class CorrectableRecordsNgoAndObserverFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Platform admins filter the corrections list by monitoring NGOs and by observers (any of each), and search
            // observers by email too. The rows name their monitoring NGO and observer. A new signature and new result
            // columns need the function dropped first.
            migrationBuilder.Sql("""DROP FUNCTION IF EXISTS "GetCorrectableRecords"(UUID, TEXT[], UUID, UUID, TEXT, TEXT, BOOLEAN, TEXT[], TEXT[], TEXT[], TEXT[], TEXT[]);""");

            migrationBuilder.Sql(
                """
                -- The records platform admins can move to another polling station: every form submission and incident report at a
                -- polling station and every quick report from a visited polling station (never citizen reports), with their observer,
                -- NGO, polling station and correction history (jsonb array, oldest first). Null arguments don't filter; recordTypes,
                -- monitoringNgoIds, monitoringObserverIds and level1..level5 keep records matching any of their values (null or
                -- empty = no filter); searchText (observer name or email, NGO name) and pollingStationNumber are ILIKE patterns; correctedOnly keeps only records that were (true) or weren't (false) corrected.
                -- SubmissionCount is how many such submissions there are. SubmissionNumber (form submissions only, null for quick and incident reports) is which of the observer's submissions of
                -- that form at that polling station the record is, by creation (ties by Id; always 1 for PSI forms). It counts all of the
                -- observer's submissions, so filters and pages never change it.
                CREATE FUNCTION "GetCorrectableRecords"(
                    electionRoundId UUID,
                    recordTypes TEXT[],
                    recordId UUID,
                    monitoringNgoIds UUID[],
                    monitoringObserverIds UUID[],
                    searchText TEXT,
                    pollingStationNumber TEXT,
                    correctedOnly BOOLEAN,
                    level1 TEXT[],
                    level2 TEXT[],
                    level3 TEXT[],
                    level4 TEXT[],
                    level5 TEXT[]
                )
                    RETURNS TABLE
                            (
                                "Id"               UUID,
                                "RecordType"       TEXT,
                                "MonitoringNgoId"  UUID,
                                "MonitoringObserverId" UUID,
                                "ObserverName"     TEXT,
                                "ObserverEmail"    TEXT,
                                "NgoName"          TEXT,
                                "FormCode"         TEXT,
                                "FormName"         TEXT,
                                "SubmittedAt"      TIMESTAMP WITH TIME ZONE,
                                "SubmissionNumber" INTEGER,
                                "SubmissionCount"  INTEGER,
                                "PollingStationId" UUID,
                                "Number"           TEXT,
                                "Level1"           TEXT,
                                "Level2"           TEXT,
                                "Level3"           TEXT,
                                "Level4"           TEXT,
                                "Level5"           TEXT,
                                "Address"          TEXT,
                                "Corrections"      JSONB
                            )
                AS
                $$
                SELECT R."Id",
                       R."RecordType",
                       MN."Id",
                       R."MonitoringObserverId",
                       U."DisplayName",
                       U."Email"::text,
                       N."Name"::text,
                       R."FormCode"::text,
                       R."FormName",
                       R."SubmittedAt",
                       R."SubmissionNumber",
                       R."SubmissionCount",
                       PS."Id",
                       PS."Number"::text,
                       PS."Level1"::text,
                       PS."Level2"::text,
                       PS."Level3"::text,
                       PS."Level4"::text,
                       PS."Level5"::text,
                       PS."Address"::text,
                       COALESCE((SELECT jsonb_agg(jsonb_build_object(
                                     'CorrectedAt', to_char(PSC."CorrectedAt" AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),
                                     'From', jsonb_build_object('Id', FPS."Id", 'Number', FPS."Number", 'Level1', FPS."Level1", 'Level2', FPS."Level2", 'Level3', FPS."Level3", 'Level4', FPS."Level4", 'Level5', FPS."Level5", 'Address', FPS."Address"),
                                     'To', jsonb_build_object('Id', TPS."Id", 'Number', TPS."Number", 'Level1', TPS."Level1", 'Level2', TPS."Level2", 'Level3', TPS."Level3", 'Level4', TPS."Level4", 'Level5', TPS."Level5", 'Address', TPS."Address")
                                   ) ORDER BY PSC."CorrectedAt")
                                 FROM "PollingStationCorrections" PSC
                                     INNER JOIN "PollingStations" FPS ON FPS."Id" = PSC."FromPollingStationId"
                                     INNER JOIN "PollingStations" TPS ON TPS."Id" = PSC."ToPollingStationId"
                                 WHERE PSC."RecordType" = R."RecordType" AND PSC."RecordId" = R."Id"), '[]'::jsonb)
                FROM (SELECT 'FormSubmission' AS "RecordType",
                             FS."Id",
                             FS."MonitoringObserverId",
                             FS."PollingStationId",
                             F."Code" AS "FormCode",
                             F."Name" ->> F."DefaultLanguage" AS "FormName",
                             FS."LastUpdatedAt" AS "SubmittedAt",
                             CASE
                                 WHEN F."FormType" = 'PSI' THEN 1
                                 ELSE (SELECT COUNT(*)::int
                                       FROM "FormSubmissions" S
                                       WHERE S."ElectionRoundId" = FS."ElectionRoundId"
                                         AND S."FormId" = FS."FormId"
                                         AND S."PollingStationId" = FS."PollingStationId"
                                         AND S."MonitoringObserverId" = FS."MonitoringObserverId"
                                         AND (S."CreatedAt", S."Id") <= (FS."CreatedAt", FS."Id"))
                             END AS "SubmissionNumber",
                             CASE
                                 WHEN F."FormType" = 'PSI' THEN 1
                                 ELSE (SELECT COUNT(*)::int
                                       FROM "FormSubmissions" S
                                       WHERE S."ElectionRoundId" = FS."ElectionRoundId"
                                         AND S."FormId" = FS."FormId"
                                         AND S."PollingStationId" = FS."PollingStationId"
                                         AND S."MonitoringObserverId" = FS."MonitoringObserverId")
                             END AS "SubmissionCount"
                      FROM "FormSubmissions" FS
                          INNER JOIN "Forms" F ON F."Id" = FS."FormId"
                      WHERE FS."ElectionRoundId" = electionRoundId
                        AND (recordTypes IS NULL OR CARDINALITY(recordTypes) = 0 OR 'FormSubmission' = ANY(recordTypes))
                        AND (recordId IS NULL OR FS."Id" = recordId)
                      UNION ALL
                      SELECT 'QuickReport' AS "RecordType",
                             QR."Id",
                             QR."MonitoringObserverId",
                             QR."PollingStationId",
                             NULL AS "FormCode",
                             NULL AS "FormName",
                             QR."LastUpdatedAt" AS "SubmittedAt",
                             NULL::int AS "SubmissionNumber",
                             NULL::int AS "SubmissionCount"
                      FROM "QuickReports" QR
                      WHERE QR."ElectionRoundId" = electionRoundId
                        AND QR."QuickReportLocationType" = 'VisitedPollingStation'
                        AND QR."PollingStationId" IS NOT NULL
                        AND (recordTypes IS NULL OR CARDINALITY(recordTypes) = 0 OR 'QuickReport' = ANY(recordTypes))
                        AND (recordId IS NULL OR QR."Id" = recordId)
                      UNION ALL
                      SELECT 'IncidentReport' AS "RecordType",
                             IR."Id",
                             IR."MonitoringObserverId",
                             IR."PollingStationId",
                             F."Code" AS "FormCode",
                             F."Name" ->> F."DefaultLanguage" AS "FormName",
                             IR."LastUpdatedAt" AS "SubmittedAt",
                             NULL::int AS "SubmissionNumber",
                             NULL::int AS "SubmissionCount"
                      FROM "IncidentReports" IR
                          INNER JOIN "Forms" F ON F."Id" = IR."FormId"
                      WHERE IR."ElectionRoundId" = electionRoundId
                        AND IR."PollingStationId" IS NOT NULL
                        AND (recordTypes IS NULL OR CARDINALITY(recordTypes) = 0 OR 'IncidentReport' = ANY(recordTypes))
                        AND (recordId IS NULL OR IR."Id" = recordId)) R
                    INNER JOIN "PollingStations" PS ON PS."Id" = R."PollingStationId"
                    INNER JOIN "MonitoringObservers" MO ON MO."Id" = R."MonitoringObserverId"
                    INNER JOIN "MonitoringNgos" MN ON MN."Id" = MO."MonitoringNgoId"
                    INNER JOIN "Ngos" N ON N."Id" = MN."NgoId"
                    INNER JOIN "Observers" O ON O."Id" = MO."ObserverId"
                    LEFT JOIN "AspNetUsers" U ON U."Id" = O."ApplicationUserId"
                WHERE (monitoringNgoIds IS NULL OR CARDINALITY(monitoringNgoIds) = 0 OR MN."Id" = ANY(monitoringNgoIds))
                  AND (monitoringObserverIds IS NULL OR CARDINALITY(monitoringObserverIds) = 0 OR R."MonitoringObserverId" = ANY(monitoringObserverIds))
                  AND (searchText IS NULL OR U."DisplayName" ILIKE searchText OR U."Email" ILIKE searchText OR N."Name" ILIKE searchText)
                  AND (pollingStationNumber IS NULL OR PS."Number" ILIKE pollingStationNumber)
                  AND (correctedOnly IS NULL OR correctedOnly = EXISTS (SELECT 1
                                                                        FROM "PollingStationCorrections" PSC
                                                                        WHERE PSC."ElectionRoundId" = electionRoundId
                                                                          AND PSC."RecordType" = R."RecordType"
                                                                          AND PSC."RecordId" = R."Id"))
                  AND (level1 IS NULL OR CARDINALITY(level1) = 0 OR PS."Level1" = ANY(level1))
                  AND (level2 IS NULL OR CARDINALITY(level2) = 0 OR PS."Level2" = ANY(level2))
                  AND (level3 IS NULL OR CARDINALITY(level3) = 0 OR PS."Level3" = ANY(level3))
                  AND (level4 IS NULL OR CARDINALITY(level4) = 0 OR PS."Level4" = ANY(level4))
                  AND (level5 IS NULL OR CARDINALITY(level5) = 0 OR PS."Level5" = ANY(level5))
                $$ LANGUAGE sql STABLE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP FUNCTION IF EXISTS "GetCorrectableRecords"(UUID, TEXT[], UUID, UUID[], UUID[], TEXT, TEXT, BOOLEAN, TEXT[], TEXT[], TEXT[], TEXT[], TEXT[]);""");

            migrationBuilder.Sql(
                """
                -- The records platform admins can move to another polling station: every form submission and incident report at a
                -- polling station and every quick report from a visited polling station (never citizen reports), with their observer,
                -- NGO, polling station and correction history (jsonb array, oldest first). Null arguments don't filter; recordTypes and
                -- level1..level5 keep records matching any of their values (null or empty = no filter); searchText and
                -- pollingStationNumber are ILIKE patterns; correctedOnly keeps only records that were (true) or weren't (false) corrected.
                -- SubmissionCount is how many such submissions there are. SubmissionNumber (form submissions only, null for quick and incident reports) is which of the observer's submissions of
                -- that form at that polling station the record is, by creation (ties by Id; always 1 for PSI forms). It counts all of the
                -- observer's submissions, so filters and pages never change it.
                CREATE FUNCTION "GetCorrectableRecords"(
                    electionRoundId UUID,
                    recordTypes TEXT[],
                    recordId UUID,
                    monitoringNgoId UUID,
                    searchText TEXT,
                    pollingStationNumber TEXT,
                    correctedOnly BOOLEAN,
                    level1 TEXT[],
                    level2 TEXT[],
                    level3 TEXT[],
                    level4 TEXT[],
                    level5 TEXT[]
                )
                    RETURNS TABLE
                            (
                                "Id"               UUID,
                                "RecordType"       TEXT,
                                "ObserverName"     TEXT,
                                "ObserverEmail"    TEXT,
                                "NgoName"          TEXT,
                                "FormCode"         TEXT,
                                "FormName"         TEXT,
                                "SubmittedAt"      TIMESTAMP WITH TIME ZONE,
                                "SubmissionNumber" INTEGER,
                                "SubmissionCount"  INTEGER,
                                "PollingStationId" UUID,
                                "Number"           TEXT,
                                "Level1"           TEXT,
                                "Level2"           TEXT,
                                "Level3"           TEXT,
                                "Level4"           TEXT,
                                "Level5"           TEXT,
                                "Address"          TEXT,
                                "Corrections"      JSONB
                            )
                AS
                $$
                SELECT R."Id",
                       R."RecordType",
                       U."DisplayName",
                       U."Email"::text,
                       N."Name"::text,
                       R."FormCode"::text,
                       R."FormName",
                       R."SubmittedAt",
                       R."SubmissionNumber",
                       R."SubmissionCount",
                       PS."Id",
                       PS."Number"::text,
                       PS."Level1"::text,
                       PS."Level2"::text,
                       PS."Level3"::text,
                       PS."Level4"::text,
                       PS."Level5"::text,
                       PS."Address"::text,
                       COALESCE((SELECT jsonb_agg(jsonb_build_object(
                                     'CorrectedAt', to_char(PSC."CorrectedAt" AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS.US"Z"'),
                                     'From', jsonb_build_object('Id', FPS."Id", 'Number', FPS."Number", 'Level1', FPS."Level1", 'Level2', FPS."Level2", 'Level3', FPS."Level3", 'Level4', FPS."Level4", 'Level5', FPS."Level5", 'Address', FPS."Address"),
                                     'To', jsonb_build_object('Id', TPS."Id", 'Number', TPS."Number", 'Level1', TPS."Level1", 'Level2', TPS."Level2", 'Level3', TPS."Level3", 'Level4', TPS."Level4", 'Level5', TPS."Level5", 'Address', TPS."Address")
                                   ) ORDER BY PSC."CorrectedAt")
                                 FROM "PollingStationCorrections" PSC
                                     INNER JOIN "PollingStations" FPS ON FPS."Id" = PSC."FromPollingStationId"
                                     INNER JOIN "PollingStations" TPS ON TPS."Id" = PSC."ToPollingStationId"
                                 WHERE PSC."RecordType" = R."RecordType" AND PSC."RecordId" = R."Id"), '[]'::jsonb)
                FROM (SELECT 'FormSubmission' AS "RecordType",
                             FS."Id",
                             FS."MonitoringObserverId",
                             FS."PollingStationId",
                             F."Code" AS "FormCode",
                             F."Name" ->> F."DefaultLanguage" AS "FormName",
                             FS."LastUpdatedAt" AS "SubmittedAt",
                             CASE
                                 WHEN F."FormType" = 'PSI' THEN 1
                                 ELSE (SELECT COUNT(*)::int
                                       FROM "FormSubmissions" S
                                       WHERE S."ElectionRoundId" = FS."ElectionRoundId"
                                         AND S."FormId" = FS."FormId"
                                         AND S."PollingStationId" = FS."PollingStationId"
                                         AND S."MonitoringObserverId" = FS."MonitoringObserverId"
                                         AND (S."CreatedAt", S."Id") <= (FS."CreatedAt", FS."Id"))
                             END AS "SubmissionNumber",
                             CASE
                                 WHEN F."FormType" = 'PSI' THEN 1
                                 ELSE (SELECT COUNT(*)::int
                                       FROM "FormSubmissions" S
                                       WHERE S."ElectionRoundId" = FS."ElectionRoundId"
                                         AND S."FormId" = FS."FormId"
                                         AND S."PollingStationId" = FS."PollingStationId"
                                         AND S."MonitoringObserverId" = FS."MonitoringObserverId")
                             END AS "SubmissionCount"
                      FROM "FormSubmissions" FS
                          INNER JOIN "Forms" F ON F."Id" = FS."FormId"
                      WHERE FS."ElectionRoundId" = electionRoundId
                        AND (recordTypes IS NULL OR CARDINALITY(recordTypes) = 0 OR 'FormSubmission' = ANY(recordTypes))
                        AND (recordId IS NULL OR FS."Id" = recordId)
                      UNION ALL
                      SELECT 'QuickReport' AS "RecordType",
                             QR."Id",
                             QR."MonitoringObserverId",
                             QR."PollingStationId",
                             NULL AS "FormCode",
                             NULL AS "FormName",
                             QR."LastUpdatedAt" AS "SubmittedAt",
                             NULL::int AS "SubmissionNumber",
                             NULL::int AS "SubmissionCount"
                      FROM "QuickReports" QR
                      WHERE QR."ElectionRoundId" = electionRoundId
                        AND QR."QuickReportLocationType" = 'VisitedPollingStation'
                        AND QR."PollingStationId" IS NOT NULL
                        AND (recordTypes IS NULL OR CARDINALITY(recordTypes) = 0 OR 'QuickReport' = ANY(recordTypes))
                        AND (recordId IS NULL OR QR."Id" = recordId)
                      UNION ALL
                      SELECT 'IncidentReport' AS "RecordType",
                             IR."Id",
                             IR."MonitoringObserverId",
                             IR."PollingStationId",
                             F."Code" AS "FormCode",
                             F."Name" ->> F."DefaultLanguage" AS "FormName",
                             IR."LastUpdatedAt" AS "SubmittedAt",
                             NULL::int AS "SubmissionNumber",
                             NULL::int AS "SubmissionCount"
                      FROM "IncidentReports" IR
                          INNER JOIN "Forms" F ON F."Id" = IR."FormId"
                      WHERE IR."ElectionRoundId" = electionRoundId
                        AND IR."PollingStationId" IS NOT NULL
                        AND (recordTypes IS NULL OR CARDINALITY(recordTypes) = 0 OR 'IncidentReport' = ANY(recordTypes))
                        AND (recordId IS NULL OR IR."Id" = recordId)) R
                    INNER JOIN "PollingStations" PS ON PS."Id" = R."PollingStationId"
                    INNER JOIN "MonitoringObservers" MO ON MO."Id" = R."MonitoringObserverId"
                    INNER JOIN "MonitoringNgos" MN ON MN."Id" = MO."MonitoringNgoId"
                    INNER JOIN "Ngos" N ON N."Id" = MN."NgoId"
                    INNER JOIN "Observers" O ON O."Id" = MO."ObserverId"
                    LEFT JOIN "AspNetUsers" U ON U."Id" = O."ApplicationUserId"
                WHERE (monitoringNgoId IS NULL OR MN."Id" = monitoringNgoId)
                  AND (searchText IS NULL OR U."DisplayName" ILIKE searchText OR N."Name" ILIKE searchText)
                  AND (pollingStationNumber IS NULL OR PS."Number" ILIKE pollingStationNumber)
                  AND (correctedOnly IS NULL OR correctedOnly = EXISTS (SELECT 1
                                                                        FROM "PollingStationCorrections" PSC
                                                                        WHERE PSC."ElectionRoundId" = electionRoundId
                                                                          AND PSC."RecordType" = R."RecordType"
                                                                          AND PSC."RecordId" = R."Id"))
                  AND (level1 IS NULL OR CARDINALITY(level1) = 0 OR PS."Level1" = ANY(level1))
                  AND (level2 IS NULL OR CARDINALITY(level2) = 0 OR PS."Level2" = ANY(level2))
                  AND (level3 IS NULL OR CARDINALITY(level3) = 0 OR PS."Level3" = ANY(level3))
                  AND (level4 IS NULL OR CARDINALITY(level4) = 0 OR PS."Level4" = ANY(level4))
                  AND (level5 IS NULL OR CARDINALITY(level5) = 0 OR PS."Level5" = ANY(level5))
                $$ LANGUAGE sql STABLE;
                """);
        }
    }
}
