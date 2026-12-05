SELECT name FROM sys.databases WHERE name IN (N'Audit', N'PropertyTax');

SELECT c.column_id, c.name, t.name AS type_name, c.max_length, c.precision, c.scale, c.is_nullable, c.is_identity,
       dc.definition AS default_def
FROM Audit.sys.columns c
JOIN Audit.sys.types t ON c.user_type_id = t.user_type_id
LEFT JOIN Audit.sys.default_constraints dc ON c.default_object_id = dc.object_id
WHERE c.object_id = OBJECT_ID(N'Audit.dbo.Users')
ORDER BY c.column_id;

SELECT i.name, i.is_unique, i.is_primary_key,
       STRING_AGG(col.name, ', ') WITHIN GROUP (ORDER BY ic.key_ordinal) AS cols
FROM Audit.sys.indexes i
JOIN Audit.sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
JOIN Audit.sys.columns col ON ic.object_id = col.object_id AND ic.column_id = col.column_id
WHERE i.object_id = OBJECT_ID(N'Audit.dbo.Users') AND i.type > 0
GROUP BY i.name, i.is_unique, i.is_primary_key;

SELECT TOP 5 UserId, UserName, Role, IsActive FROM Audit.dbo.Users ORDER BY UserId;

SELECT c.name, t.name AS type_name, c.max_length, c.is_nullable, c.is_identity,
       dc.definition AS default_def
FROM Audit.sys.columns c
JOIN Audit.sys.types t ON c.user_type_id = t.user_type_id
LEFT JOIN Audit.sys.default_constraints dc ON c.default_object_id = dc.object_id
WHERE c.object_id = OBJECT_ID(N'Audit.dbo.LoginEvents')
ORDER BY c.column_id;
