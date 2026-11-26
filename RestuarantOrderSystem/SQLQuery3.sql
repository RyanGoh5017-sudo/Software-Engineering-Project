
SELECT * FROM dbo.Orders WHERE TableId IS NULL OR UserId IS NULL;

UPDATE dbo.Orders SET TableId = 1 WHERE TableId IS NULL;