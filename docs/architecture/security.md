# Безопасность исполнения пользовательского C#

Уровни защиты (от слабого к сильному):

1. **ApiGuard** (компиляция): запрет System.IO/Net/Reflection/Diagnostics/Threading, Environment, Type/GetType, Random/DateTime и др.
   Это defense in depth, а не граница безопасности.
2. **Allowlist ссылок**: пользовательская сборка видит только CoreLib, System.Runtime, System.Collections, System.Linq, Greenbyte.Sdk.
3. **Отдельный процесс**: пустое окружение, `DOTNET_GCHeapHardLimit`, таймаут + `Kill(entireProcessTree)`, лимит размера вывода, лимит параллельных запусков.
4. **Лимит команд** внутри симуляции.
5. **Контейнер** (docker-compose): read-only FS, `cap_drop: ALL`, `no-new-privileges`, лимиты памяти/PIDs.

## Известные пробелы (до production)

- Worker в одном контейнере с API: сетевой доступ процесса не заблокирован на уровне ОС. Нужен контейнер/namespace на каждый запуск без сети (или gVisor/Firecracker) и отдельная модель угроз.
- Нет лимита CPU на процесс (только общий `cpus` контейнера и таймаут).
- Тесты на «побег» (reflection, P/Invoke, fork-bomb) пока написаны только на уровне компилятора.
- Запрет по именам символов может иметь обходы — не полагаться на него в одиночку.
