# Задание 2. Серверная часть и тесты

В [Bulki/backend/BulkiApi](Bulki/backend/BulkiApi) находятся API на C# и скрипт базы данных. Запуск из этой папки задания — `dotnet run --project Bulki/backend/BulkiApi`. Проверка подключения доступна по адресу http://localhost:5187/db-check.

- [Модульные тесты](Bulki/BulkiTests) запускаются командой `dotnet test Bulki/BulkiTests`.
- [Тесты методом чёрного ящика](Bulki/BlackBoxTests.md) охватывают сценарии всех этапов.
- [Снимки и экспорт схем](скриншоты) содержат результаты запросов и три PNG. Исходники блок-схем открываются в draw.io.
