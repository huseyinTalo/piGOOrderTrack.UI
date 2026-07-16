-- ============================================================================
-- Id sağlık kontrolü ve onarım scripti (elle, tek seferlik — SSMS'te çalıştırın)
-- 1) Id = 0 satırları TESPİT eder (raporlar; otomatik silmez).
-- 2) Her tabloda IDENTITY sayacı ile MAX(Id) tutarlılığını kontrol eder ve
--    gerekiyorsa DBCC CHECKIDENT ile reseed eder.
-- Script idempotenttir: tekrar çalıştırmak veri bozmaz.
-- ============================================================================

SET NOCOUNT ON;

-- ---------------------------------------------------------------------------
-- 1) Id = 0 satır tespiti
--    Normal şartlarda IDENTITY hiçbir zaman 0 üretmez; Id=0 satırlar geçmişte
--    IDENTITY_INSERT açıkken elle yazılmış/bozuk kayıtlardır.
--    NOT: FK bağı olabileceği için otomatik DELETE YAPILMAZ — önce raporu inceleyin.
-- ---------------------------------------------------------------------------
DECLARE @t TABLE (TableName sysname, ZeroIdRows int);

INSERT INTO @t SELECT 'Categories',     COUNT(*) FROM Categories     WHERE Id = 0;
INSERT INTO @t SELECT 'Products',       COUNT(*) FROM Products       WHERE Id = 0;
INSERT INTO @t SELECT 'Regions',        COUNT(*) FROM Regions        WHERE Id = 0;
INSERT INTO @t SELECT 'Tables',         COUNT(*) FROM Tables         WHERE Id = 0;
INSERT INTO @t SELECT 'PaymentMethods', COUNT(*) FROM PaymentMethods WHERE Id = 0;
INSERT INTO @t SELECT 'Orders',         COUNT(*) FROM Orders         WHERE Id = 0;
INSERT INTO @t SELECT 'OrderItems',     COUNT(*) FROM OrderItems     WHERE Id = 0;
INSERT INTO @t SELECT 'Payments',       COUNT(*) FROM Payments       WHERE Id = 0;
INSERT INTO @t SELECT 'StockMovements', COUNT(*) FROM StockMovements WHERE Id = 0;

SELECT TableName, ZeroIdRows,
       CASE WHEN ZeroIdRows > 0 THEN '>>> INCELE: Id=0 satir var' ELSE 'temiz' END AS Durum
FROM @t ORDER BY ZeroIdRows DESC, TableName;

-- Id=0 satırları incelemek için (gerekirse):
-- SELECT * FROM OrderItems WHERE Id = 0;
-- Karar verdikten sonra FK bağlarını çözüp elle silin; ardından reseed bölümünü çalıştırın.

-- ---------------------------------------------------------------------------
-- 2) IDENTITY sayacı tutarlılığı: sayaç MAX(Id)'den küçükse bir sonraki insert
--    çakışır ("EF 5 verdi, 6 kaydoldu" benzeri sapmaların tipik nedeni).
--    RESEED yalnızca sayaç geride kaldıysa yapılır (idempotent).
-- ---------------------------------------------------------------------------
DECLARE @name sysname, @sql nvarchar(max), @max bigint, @seed bigint;

DECLARE c CURSOR FOR
    SELECT t.name FROM sys.tables t
    WHERE t.name IN ('Categories','Products','Regions','Tables','PaymentMethods',
                     'Orders','OrderItems','Payments','StockMovements');
OPEN c;
FETCH NEXT FROM c INTO @name;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'SELECT @m = ISNULL(MAX(Id), 0) FROM ' + QUOTENAME(@name) + N';';
    EXEC sp_executesql @sql, N'@m bigint OUTPUT', @m = @max OUTPUT;
    SET @seed = CONVERT(bigint, IDENT_CURRENT(@name));

    IF @seed < @max
    BEGIN
        PRINT @name + ': sayac (' + CONVERT(varchar, @seed) + ') < MAX(Id) (' + CONVERT(varchar, @max) + ') -> RESEED';
        SET @sql = N'DBCC CHECKIDENT (' + QUOTENAME(@name, '''') + N', RESEED, ' + CONVERT(nvarchar, @max) + N');';
        EXEC sp_executesql @sql;
    END
    ELSE
        PRINT @name + ': sayac tutarli (' + CONVERT(varchar, @seed) + ' >= ' + CONVERT(varchar, @max) + ')';

    FETCH NEXT FROM c INTO @name;
END
CLOSE c; DEALLOCATE c;
