using Greenbyte.Domain;

namespace Greenbyte.GameEngine;

/// <summary>
/// 23 миссии по этапам программы (ТЗ, раздел 3): команды → условия → циклы → данные → методы.
/// Порядок в списке = порядок прохождения. Идентификаторы стабильны (на них ссылается БД).
/// </summary>
internal static class Missions
{
    private static DialogLine B(string text) => new("BYTE", text);
    private static DialogLine G(string text) => new("GREEN-01", text);

    private static Dictionary<string, int> Items(params (string Item, int Qty)[] items) =>
        items.ToDictionary(i => i.Item, i => i.Qty);

    private static Func<World> Map(string[] rows, MapOptions? o = null) => () => MapBuilder.Build(rows, o);
    private static Variant V(string name, string[] rows, MapOptions? o = null) => new(name, Map(rows, o));

    private static readonly string[] SameRowRipePlan = { ".......", ">WwWwW.", "......." };

    public static IReadOnlyList<Level> All { get; } = new Level[]
    {
        // ======================= Этап 1. Первые команды =======================
        new()
        {
            Id = "level-01", Title = "Первый урожай", Stage = 1, Difficulty = 1, Xp = 50,
            Description = "Станция GREEN-01 пробуждается. Перед роботом BYTE растёт созревшая пшеница. " +
                          "Подойди к растениям и собери 2 колоса. Каждая команда стоит энергии — чем меньше действий, тем выше оценка.",
            StarterCode = "// Робот BYTE стоит лицом на восток.\nDrone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\n",
            Goal = Goals.Harvest("Wheat", 2, "Собрать 2 колоса пшеницы"),
            OptimalCommands = 4, OptimalEnergy = 6,
            CreateWorld = Map(new[]
            {
                "........", "......#.", "........", ">WWWW#..",
                "........", "...w;...", "..#.....", "........"
            }, new MapOptions(Items: Items(("WheatSeed", 5)))),
            Dialog = new[]
            {
                G("Системы запускаются. Добро пожаловать на станцию GREEN-01, оператор."),
                B("Я BYTE, твой робот. Я умею только то, что ты напишешь в коде. Каждая строка — одна команда."),
                B("Начнём просто: шагни вперёд и собери колос.")
            },
            Concept = new Concept("Команда — это вызов метода",
                "Программа — это список команд, которые выполняются сверху вниз. Каждая команда заканчивается точкой с запятой.",
                "Drone.MoveForward();\nDrone.Harvest();"),
            Hints = new[]
            {
                "Робот смотрит на восток. Пшеница — прямо по ходу.",
                "Шагни вперёд: Drone.MoveForward(); Затем собери: Drone.Harvest();",
                "Повтори пару «шаг + сбор» два раза. Это уже записано в стартовом коде — просто нажми Run."
            }
        },
        new()
        {
            Id = "level-03", Title = "Поворот", Stage = 1, Difficulty = 1, Xp = 50,
            Description = "Зерно растёт к югу от робота, а он смотрит на восток. Сначала нужно повернуться.",
            StarterCode = "// Зерно растёт к югу. Робот смотрит на восток.\nDrone.TurnRight();\n// дальше — сам\n",
            Goal = Goals.Harvest("Wheat", 1, "Собрать 1 колос пшеницы"),
            OptimalCommands = 5, OptimalEnergy = 5,
            CreateWorld = Map(new[] { "......", ".>....", "......", "......", ".W....", "......" }),
            Dialog = new[]
            {
                B("Колос на юге, а я смотрю на восток. Идти боком я не умею."),
                G("Команды TurnLeft() и TurnRight() поворачивают робота на месте. Поворот бесплатный, но занимает один такт.")
            },
            Hints = new[]
            {
                "Север — вверх, юг — вниз. Робот сейчас смотрит на восток (вправо).",
                "TurnRight() повернёт его лицом на юг.",
                "TurnRight(); затем MoveForward() три раза; затем Harvest()."
            }
        },
        new()
        {
            Id = "level-04", Title = "Посадка и полив", Stage = 1, Difficulty = 1, Xp = 60,
            Description = "Посади морковь прямо под роботом и поливай, пока она не созреет (3 полива). Затем собери урожай.",
            StarterCode = "// Посади морковь под собой, поливай, пока не созреет, и собери.\nDrone.Plant(\"Carrot\");\n",
            Goal = Goals.Harvest("Carrot", 1, "Вырастить и собрать 1 морковь"),
            OptimalCommands = 5, OptimalEnergy = 7,
            CreateWorld = Map(new[] { ".....", ".>...", "....." }, new MapOptions(Items: Items(("CarrotSeed", 3)))),
            Dialog = new[]
            {
                G("Растения растут только после полива. Каждый полив — один шаг роста."),
                B("В скобках у команды можно передать значение: Plant(\"Carrot\") — посадить именно морковь.")
            },
            Concept = new Concept("Аргументы",
                "В скобках после имени метода передают аргументы — данные для команды. Текст пишут в двойных кавычках.",
                "Drone.Plant(\"Carrot\");"),
            Hints = new[]
            {
                "Морковь созревает за 3 шага роста. Каждый Water() даёт один шаг.",
                "Посади, затем вызови Drone.Water(); три раза.",
                "Plant, Water, Water, Water, Harvest."
            }
        },
        new()
        {
            Id = "level-05", Title = "Маленький огород", Stage = 1, Difficulty = 1, Xp = 70,
            Description = "Посади и полей три растения подряд. Между растениями — шаг вперёд.",
            StarterCode = "// Посади и полей три растения подряд.\nDrone.Plant(\"Wheat\");\nDrone.Water();\n",
            Goal = Goals.PlantedAndWatered(3, "Посадить и полить 3 растения"),
            OptimalCommands = 8, OptimalEnergy = 11,
            CreateWorld = Map(new[] { "......", ">.....", "......" }, new MapOptions(Items: Items(("WheatSeed", 5)))),
            Dialog = new[]
            {
                B("Теперь комбинация: посадить, полить, шагнуть — и снова."),
                G("Порядок команд важен: сначала посадка, потом полив. Полить пустую клетку нельзя.")
            },
            Hints = new[]
            {
                "Одна «грядка» — это Plant и Water.",
                "После грядки сделай MoveForward(), чтобы встать на новую клетку.",
                "Plant, Water, MoveForward — и так три раза (последний шаг не нужен)."
            }
        },
        new()
        {
            Id = "level-06", Title = "Найди ошибку", Stage = 1, Difficulty = 1, Xp = 70,
            Description = "В программе две ошибки. Компилятор подчеркнёт одну из них красным. Исправь код и собери 3 колоса.",
            StarterCode = "Drone.MoveForward()\nDrone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvset();\nDrone.MoveForward();\nDrone.Harvest();\n",
            Goal = Goals.Harvest("Wheat", 3, "Исправить код и собрать 3 колоса"),
            OptimalCommands = 7, OptimalEnergy = 10,
            CreateWorld = Map(new[] { "......", ">.WWW.", "......" }),
            Dialog = new[]
            {
                B("Моя программа не запускается! Редактор подчёркивает строку красным."),
                G("Это ошибка компиляции. Компилятор находит их до запуска: наведи курсор на красную линию — там причина.")
            },
            Concept = new Concept("Ошибки компиляции",
                "Если в коде опечатка или нет «;», программа не запустится. Сообщение показывает строку и причину. Читай его внимательно.",
                "Drone.MoveForward();   // верно\nDrone.MoveForward()    // ошибка: ; expected"),
            Hints = new[]
            {
                "Первая ошибка в первой строке: чего-то не хватает в конце.",
                "Каждая команда заканчивается точкой с запятой.",
                "Вторая ошибка — опечатка в названии: Harvset вместо Harvest."
            }
        },

        // ======================= Этап 2. Условия =======================
        new()
        {
            Id = "level-07", Title = "Только спелые", Stage = 2, Difficulty = 2, Xp = 90,
            Description = "В ряду растут и спелые колосья, и ростки. Harvest() по ростку вырвет его! Собери всё спелое и не трогай ростки. На других полях спелые растения лежат иначе.",
            StarterCode = "// Осторожно: Harvest() по ростку вырвет его.\n// Проверяй клетку: Drone.CanHarvest() возвращает true, если можно собирать.\nDrone.MoveForward();\nif (Drone.CanHarvest())\n{\n    Drone.Harvest();\n}\n",
            Goal = Goals.ClearRipe("Собрать все спелые колосья, не вырвав ни одного ростка"),
            OptimalCommands = 8, OptimalEnergy = 11,
            CreateWorld = Map(SameRowRipePlan),
            Variants = new[]
            {
                V("Другой порядок растений", new[] { ".......", ">wWwWW.", "......." }),
                V("Ещё один порядок", new[] { ".......", ">WWwwW.", "......." })
            },
            Dialog = new[]
            {
                B("Я не умею отличать спелое от неспелого. Если ударю по ростку — он погибнет."),
                G("Научи его проверять: условие if выполняет команду только когда выражение истинно.")
            },
            Concept = new Concept("if — условие",
                "if проверяет выражение в скобках. Команды в фигурных скобках выполнятся, только если оно true. CanHarvest() отвечает true или false.",
                "if (Drone.CanHarvest())\n{\n    Drone.Harvest();\n}"),
            Hints = new[]
            {
                "Перед каждым сбором проверяй CanHarvest().",
                "Шаг вперёд, затем: if (Drone.CanHarvest()) { Drone.Harvest(); }",
                "Нужно пройти 5 клеток. Пока без циклов — повтори пару строк 5 раз."
            }
        },
        new()
        {
            Id = "level-08", Title = "Если… иначе", Stage = 2, Difficulty = 2, Xp = 100,
            Description = "Спелое собери, а к ростку отнесись бережно — полей его. К концу каждое растение должно быть обработано.",
            StarterCode = "// Спелое — собери, иначе — полей.\nDrone.MoveForward();\nif (Drone.CanHarvest())\n{\n    Drone.Harvest();\n}\nelse\n{\n    Drone.Water();\n}\n",
            Goal = Goals.HarvestOrWater("Собрать спелое, полить неспелое, ничего не вырвав"),
            OptimalCommands = 10, OptimalEnergy = 13,
            CreateWorld = Map(SameRowRipePlan),
            Variants = new[]
            {
                V("Другой порядок растений", new[] { ".......", ">wWwWW.", "......." }),
                V("Ещё один порядок", new[] { ".......", ">WWwwW.", "......." })
            },
            Dialog = new[]
            {
                B("Если растение спелое — собираю. А если нет?"),
                G("else — «иначе». Эта ветка выполнится, когда условие ложно.")
            },
            Concept = new Concept("else — иначе",
                "К if можно добавить else: он выполняется, когда условие не сработало. Так программа выбирает одно из двух действий.",
                "if (Drone.CanHarvest())\n{\n    Drone.Harvest();\n}\nelse\n{\n    Drone.Water();\n}"),
            Hints = new[]
            {
                "Каждая клетка требует решения: собрать или полить.",
                "if (CanHarvest()) { Harvest(); } else { Water(); }",
                "Повтори блок «шаг + решение» для каждой из 5 клеток."
            }
        },
        new()
        {
            Id = "level-09", Title = "Нужная культура", Stage = 2, Difficulty = 2, Xp = 120,
            Description = "В ряду смешаны морковь и пшеница. Нужна только спелая морковь — собери 3 штуки, пшеницу не трогай. Drone.Scan() расскажет, что растёт на клетке.",
            StarterCode = "// Drone.Scan() возвращает данные о клетке: Crop, IsRipe, Stage.\nDrone.MoveForward();\nvar cell = Drone.Scan();\nif (cell.Crop == \"Carrot\" && cell.IsRipe)\n{\n    Drone.Harvest();\n}\n",
            Goal = Goals.HarvestOnly("Carrot", 3, "Собрать 3 спелые моркови, не собирая другое"),
            OptimalCommands = 15, OptimalEnergy = 18,
            CreateWorld = Map(new[] { "........", ">CWCcWC.", "........" }),
            Variants = new[]
            {
                V("Другой порядок культур", new[] { "........", ">WCCWcC.", "........" }),
                V("Ещё один порядок", new[] { "........", ">CcWCCW.", "........" })
            },
            Dialog = new[]
            {
                B("Тут и морковь, и пшеница, и все в разных стадиях. Сканер скажет, что перед нами."),
                G("Scan() стоит 1 энергии. Он возвращает объект с полями Crop (название) и IsRipe (спелость).")
            },
            Concept = new Concept("&& — «и», || — «или», ! — «не»",
                "&& истинно, когда истинны оба условия. || — когда хотя бы одно. ! меняет true на false. Сравнивают через == (равно).",
                "if (cell.Crop == \"Carrot\" && cell.IsRipe)\n{\n    Drone.Harvest();\n}"),
            Hints = new[]
            {
                "Нужно два условия сразу: это морковь И она спелая.",
                "var cell = Drone.Scan(); потом if (cell.Crop == \"Carrot\" && cell.IsRipe)",
                "Скан и проверка — на каждой из 6 клеток после шага вперёд."
            }
        },
        new()
        {
            Id = "level-10", Title = "Низкий заряд", Stage = 2, Difficulty = 2, Xp = 120,
            Description = "У робота мало энергии, а на ряд колосьев нужно 12. Он стоит на зарядной станции. На других полях заряд будет другим — проверяй его перед работой.",
            StarterCode = "// Робот стоит на зарядной станции.\n// Drone.Energy — текущий заряд, Drone.Recharge() — зарядиться.\nDrone.MoveForward();\nDrone.Harvest();\n",
            Goal = Goals.ClearRipe("Собрать весь урожай в ряду"),
            OptimalCommands = 9, OptimalEnergy = 12,
            CreateWorld = Map(new[] { "......", "]WWWW.", "......" }, new MapOptions(Energy: 8, MaxEnergy: 50)),
            Variants = new[]
            {
                V("Полный заряд", new[] { "......", "]WWWW.", "......" }, new MapOptions(Energy: 50)),
                V("Почти нулевой заряд", new[] { "......", "]WWWW.", "......" }, new MapOptions(Energy: 3, MaxEnergy: 50))
            },
            Dialog = new[]
            {
                B("Мой заряд — 8. Работа стоит 12. Я встану на половине дороги."),
                G("Не стоит гадать: сравни Drone.Energy с нужным числом. Станция заряжает бесплатно.")
            },
            Concept = new Concept("Сравнения: <, >, <=, >=",
                "Числа сравнивают операторами. Результат — bool: true или false. Его удобно подставлять в if.",
                "if (Drone.Energy < 12)\n{\n    Drone.Recharge();\n}"),
            Hints = new[]
            {
                "Ряд требует 12 энергии: 4 шага и 4 сбора.",
                "Перед началом: if (Drone.Energy < 12) { Drone.Recharge(); }",
                "После проверки — четыре раза «шаг + сбор»."
            }
        },

        // ======================= Этап 3. Циклы =======================
        new()
        {
            Id = "level-11", Title = "Цикл for", Stage = 3, Difficulty = 2, Xp = 130,
            Description = "Ряд спелой пшеницы. Не пиши одно и то же много раз — повтори в цикле. На других полях ряд длиннее или короче, поле — до 7 клеток вперёд.",
            StarterCode = "// Повторяй шаг и сбор в цикле for.\nfor (int i = 0; i < 3; i++)\n{\n    Drone.MoveForward();\n    Drone.Harvest();\n}\n",
            Goal = Goals.ClearRipe("Собрать весь ряд пшеницы"),
            OptimalCommands = 12, OptimalEnergy = 17,
            CreateWorld = Map(new[] { "........", ">WWWWW..", "........" }),
            Variants = new[]
            {
                V("Короткий ряд", new[] { "........", ">WWW....", "........" }),
                V("Ряд до края поля", new[] { "........", ">WWWWWWW", "........" })
            },
            Dialog = new[]
            {
                B("Я заметил: «шаг и сбор» повторяется снова и снова. Ты устал печатать?"),
                G("Циклы повторяют блок команд заданное число раз. Лишние шаги упрутся в край поля — это безопасно.")
            },
            Concept = new Concept("for — цикл со счётчиком",
                "for (int i = 0; i < N; i++) повторяет блок N раз. int i — счётчик, начинается с 0 и растёт на 1 после каждого прохода.",
                "for (int i = 0; i < 5; i++)\n{\n    Drone.MoveForward();\n    Drone.Harvest();\n}"),
            Hints = new[]
            {
                "Один проход = шаг вперёд + сбор.",
                "В стартовом коде цикл идёт 3 раза — а ряд длиннее.",
                "На других полях ряд может быть длиннее. Поле — 8 клеток, считай до 7 шагов."
            }
        },
        new()
        {
            Id = "level-12", Title = "Цикл while", Stage = 3, Difficulty = 2, Xp = 140,
            Description = "Не знаешь, сколько шагов до урожая? Иди, пока не дойдёшь, и собирай, пока спелые не кончатся. После ряда лежит росток — не задень его!",
            StarterCode = "// Сначала дойди до первого спелого растения.\nwhile (!Drone.CanHarvest())\n{\n    Drone.MoveForward();\n}\n",
            Goal = Goals.ClearRipe("Дойти до урожая и собрать весь ряд, не задев ростки"),
            OptimalCommands = 9, OptimalEnergy = 12,
            CreateWorld = Map(new[] { "........", ">..WWW.w", "........" }),
            Variants = new[]
            {
                V("Другое расстояние", new[] { "........", ">.WWWW.w", "........" }),
                V("Урожай дальше", new[] { "........", ">....WW.", "........" }),
                V("Ростки сразу за рядом", new[] { "........", ">..WW.ww", "........" })
            },
            Dialog = new[]
            {
                B("Сколько шагов до пшеницы? Не знаю. Просто иду, пока не увижу."),
                G("while повторяет блок, пока условие истинно. Условие проверяется перед каждым проходом.")
            },
            Concept = new Concept("while — цикл с условием",
                "while (условие) повторяет блок, пока условие истинно. Когда оно станет ложным, цикл закончится. Следи, чтобы условие когда-нибудь менялось — иначе цикл бесконечный.",
                "while (!Drone.CanHarvest())\n{\n    Drone.MoveForward();\n}"),
            Hints = new[]
            {
                "Два этапа: дойти до урожая, затем собирать.",
                "Второй цикл: while (Drone.CanHarvest()) { Harvest(); MoveForward(); }",
                "После последнего спелого растения цикл сам остановится — не нужно считать шаги."
            }
        },
        new()
        {
            Id = "level-13", Title = "Засеять ряд", Stage = 3, Difficulty = 2, Xp = 140,
            Description = "Засей весь ряд пшеницей. Семян хватит. На других полях ряд короче, а в конце может быть камень — это не должно ломать программу.",
            StarterCode = "// Засей ряд: посадить, шаг вперёд — в цикле.\nfor (int i = 0; i < 3; i++)\n{\n    Drone.Plant(\"Wheat\");\n    Drone.MoveForward();\n}\n",
            Goal = Goals.RowPlanted(1, "Засеять все клетки ряда"),
            OptimalCommands = 16, OptimalEnergy = 23,
            CreateWorld = Map(new[] { "........", ">.......", "........" }, new MapOptions(Items: Items(("WheatSeed", 8)))),
            Variants = new[]
            {
                V("Камень в конце ряда", new[] { "........", ">......#", "........" }, new MapOptions(Items: Items(("WheatSeed", 8)))),
                V("Короткое поле", new[] { ".....", ">....", "....." }, new MapOptions(Items: Items(("WheatSeed", 8))))
            },
            Dialog = new[]
            {
                B("Сеять руками клетку за клеткой — скучно. Цикл сделает это за меня."),
                G("Подсчитай клетки в ряду и укажи в цикле нужное число проходов.")
            },
            Hints = new[]
            {
                "Один проход цикла = посадить + шаг вперёд.",
                "Ряд — 8 клеток. Сколько проходов нужно?",
                "На коротких полях лишние проходы безвредны: Plant на занятой клетке просто не сработает."
            }
        },
        new()
        {
            Id = "level-14", Title = "Вложенные циклы", Stage = 3, Difficulty = 3, Xp = 200,
            Description = "Засей всё поле «змейкой»: ряд за рядом, разворачиваясь у стены. Размер поля может отличаться — ориентируйся по стене: MoveForward() возвращает false, когда дальше идти нельзя.",
            StarterCode = "// MoveForward() возвращает false, если впереди стена.\n// Засей первый ряд до стены:\ndo\n{\n    Drone.Plant(\"Wheat\");\n}\nwhile (Drone.MoveForward());\n",
            Goal = Goals.AllPlanted("Засеять каждую клетку поля"),
            OptimalCommands = 38, OptimalEnergy = 44,
            CreateWorld = Map(new[] { ">....", ".....", "....." }, new MapOptions(Energy: 100, Items: Items(("WheatSeed", 40)))),
            Variants = new[]
            {
                V("Узкое поле", new[] { ">...", "....", "...." }, new MapOptions(Energy: 100, Items: Items(("WheatSeed", 40)))),
                V("Высокое поле", new[] { ">..", "...", "...", "..." }, new MapOptions(Energy: 100, Items: Items(("WheatSeed", 40)))),
                V("Широкое низкое поле", new[] { ">.....", "......" }, new MapOptions(Energy: 100, Items: Items(("WheatSeed", 40))))
            },
            Dialog = new[]
            {
                B("Поле больше одного ряда. После ряда нужно развернуться и перейти на следующий."),
                G("Ряд — это внутренний цикл. Переход между рядами — внешний. Разворачивайся то вправо, то влево: так выйдет змейка.")
            },
            Concept = new Concept("Вложенные циклы и do…while",
                "Цикл можно поместить внутрь другого. do…while сначала выполняет блок, а потом проверяет условие. Bool-переменная помогает чередовать направление.",
                "bool right = true;\nwhile (true)\n{\n    do { Drone.Plant(\"Wheat\"); } while (Drone.MoveForward());\n    if (right) Drone.TurnRight(); else Drone.TurnLeft();\n    if (!Drone.MoveForward()) break;\n    if (right) Drone.TurnRight(); else Drone.TurnLeft();\n    right = !right;\n}"),
            Hints = new[]
            {
                "Один ряд: do { Plant } while (MoveForward()). Дальше — переход на следующий ряд.",
                "У стены: TurnRight, шаг вперёд, TurnRight (разворот на запад). Потом TurnLeft, шаг, TurnLeft.",
                "Запомни, куда поворачивать, в bool-переменной: right = !right. Если шаг на следующий ряд не удался — это последний ряд (break)."
            }
        },

        // Производственная цепочка (Фаза 4) — закрепление циклов
        new()
        {
            Id = "level-02", Title = "Первый заказ", Stage = 3, Difficulty = 3, Xp = 200,
            Description = "Пришёл заказ: 2 муки. Цепочка: поле → робот → мельница → склад → заказ. Собери пшеницу, переработай её на мельнице (2 пшеницы → 1 мука), сдай муку на склад и выполни заказ.",
            StarterCode = "// Заказ: 2 Flour (мука). Пшеница → мельница (Process) → склад (Deposit) → Deliver.\n// Мельница на клетке x=5, склад на клетке x=7. Робот стоит на x=0 лицом на восток.\nDrone.MoveForward();\nDrone.Harvest();\n// TODO: собери остальные колосья, дойди до мельницы, Drone.Process(),\n// затем дойди до склада: Drone.Deposit(); Drone.Deliver();\n",
            Goal = Goals.Orders(1, "Выполнить заказ: 2 муки"),
            OptimalCommands = 15, OptimalEnergy = 21,
            CreateWorld = Map(new[]
            {
                "......T.", "........", ">WWWWM.H", "........",
                "E..~~...", ".Tff.ss.", "..#..T..", "........"
            }, new MapOptions(
                Items: Items(("WheatSeed", 5), ("CarrotSeed", 3), ("Fertilizer", 2)),
                Orders: new[] { new Order { Id = "order-1", Item = "Flour", Quantity = 2, RewardCredits = 40 } })),
            Dialog = new[]
            {
                G("Входящий заказ: 2 единицы муки. Награда — 40 кредитов."),
                B("Мука делается на мельнице из пшеницы. Потом её нужно сдать на склад и отчитаться.")
            },
            Hints = new[]
            {
                "Цепочка: собрать 4 пшеницы → мельница (x=5) → склад (x=7).",
                "На мельнице вызови Process() дважды: каждая партия — 2 пшеницы → 1 мука.",
                "На складе: Deposit() сдаёт всё, Deliver() закрывает заказ."
            }
        },

        // ======================= Этап 4. Данные =======================
        new()
        {
            Id = "level-16", Title = "Переменные", Stage = 4, Difficulty = 2, Xp = 150,
            Description = "Заказ на ровно 5 колосьев — не больше и не меньше. Считай собранное в переменной. На других полях спелые колосья лежат по-другому, а ростки трогать нельзя.",
            StarterCode = "// Считай собранное в переменной.\nint collected = 0;\n",
            Goal = Goals.HarvestExactly(5, "Собрать ровно 5 колосьев"),
            OptimalCommands = 10, OptimalEnergy = 15,
            CreateWorld = Map(new[] { "........", ">WWWWWWW", "........" }),
            Variants = new[]
            {
                V("Ростки среди колосьев", new[] { "........", ">WwWWWWW", "........" }),
                V("Росток в начале", new[] { "........", ">wWWWWWW", "........" })
            },
            Dialog = new[]
            {
                B("Заказ на ровно 5 колосьев. Если соберу 6 — потеряю бонус."),
                G("Программе нужна память. Переменная — это именованная ячейка, где можно хранить число.")
            },
            Concept = new Concept("Переменные и int",
                "int — тип «целое число». Переменную объявляют, называют и (обычно) сразу задают значение. ++ увеличивает число на 1.",
                "int collected = 0;\ncollected++;\nwhile (collected < 5) { ... }"),
            Hints = new[]
            {
                "Заведи счётчик: int collected = 0; Увеличивай его после каждого сбора.",
                "Цикл с условием: while (collected < 5) { ... }",
                "Внутри: шаг вперёд; если можно собрать — собери и collected++."
            }
        },
        new()
        {
            Id = "level-17", Title = "Строки и культуры", Stage = 4, Difficulty = 2, Xp = 150,
            Description = "Посади 3 пшеницы, а затем 3 моркови подряд. Название культуры храни в строковой переменной и меняй её по ходу.",
            StarterCode = "// string хранит текст. Сначала — пшеница, потом — морковь.\nstring crop = \"Wheat\";\nDrone.Plant(crop);\nDrone.MoveForward();\n",
            Goal = Goals.PlantedAtLeast(new Dictionary<string, int> { ["Wheat"] = 3, ["Carrot"] = 3 },
                "Посадить 3 пшеницы и 3 моркови"),
            OptimalCommands = 12, OptimalEnergy = 18,
            CreateWorld = Map(new[] { "........", ">.......", "........" },
                new MapOptions(Items: Items(("WheatSeed", 4), ("CarrotSeed", 4)))),
            Variants = new[]
            {
                V("Короткое поле, мало семян", new[] { "......", ">.....", "......" },
                    new MapOptions(Items: Items(("WheatSeed", 3), ("CarrotSeed", 3)))),
                V("Песчаная почва", new[] { "........", ">.ss....", "........" },
                    new MapOptions(Items: Items(("WheatSeed", 4), ("CarrotSeed", 4))))
            },
            Dialog = new[]
            {
                B("До сих пор я садил одно и то же. Теперь нужны две культуры."),
                G("Название культуры — это текст. Его можно положить в переменную и подставлять в Plant().")
            },
            Concept = new Concept("string — текст",
                "string хранит текст в кавычках. Значение переменной можно менять, и это изменение увидят все команды ниже.",
                "string crop = \"Wheat\";\nDrone.Plant(crop);\ncrop = \"Carrot\";\nDrone.Plant(crop);"),
            Hints = new[]
            {
                "string crop = \"Wheat\"; — переменная с названием культуры.",
                "Сажай в цикле по 6 клеток. После третьей клетки поменяй crop на \"Carrot\".",
                "if (i == 3) { crop = \"Carrot\"; }"
            }
        },
        new()
        {
            Id = "level-18", Title = "Массив семян", Stage = 4, Difficulty = 2, Xp = 170,
            Description = "Посади по одному растению четырёх культур: пшеницу, морковь, картофель и кукурузу. Перечисли культуры в массиве и обойди их в foreach.",
            StarterCode = "// Массив хранит несколько значений. foreach перебирает их по очереди.\nstring[] crops = { \"Wheat\", \"Carrot\", \"Potato\", \"Corn\" };\n",
            Goal = Goals.PlantedAtLeast(new Dictionary<string, int> { ["Wheat"] = 1, ["Carrot"] = 1, ["Potato"] = 1, ["Corn"] = 1 },
                "Посадить по одному растению четырёх культур"),
            OptimalCommands = 8, OptimalEnergy = 12,
            CreateWorld = Map(new[] { ".......", ">......", "......." },
                new MapOptions(Items: Items(("WheatSeed", 2), ("CarrotSeed", 2), ("PotatoSeed", 2), ("CornSeed", 2)))),
            Variants = new[]
            {
                V("Мало семян", new[] { ".....", ">....", "....." },
                    new MapOptions(Items: Items(("WheatSeed", 1), ("CarrotSeed", 1), ("PotatoSeed", 1), ("CornSeed", 1))))
            },
            Dialog = new[]
            {
                B("Четыре культуры — это четыре одинаковых блока. Скучно."),
                G("Массив хранит ряд значений. foreach берёт их по очереди — без счётчика и без ошибок «на единицу».")
            },
            Concept = new Concept("Массивы и foreach",
                "string[] — массив строк. Значения задают в фигурных скобках через запятую. foreach выполняет блок для каждого элемента.",
                "string[] crops = { \"Wheat\", \"Carrot\" };\nforeach (string crop in crops)\n{\n    Drone.Plant(crop);\n    Drone.MoveForward();\n}"),
            Hints = new[]
            {
                "Массив уже объявлен. Осталось его обойти.",
                "foreach (string crop in crops) { ... }",
                "Внутри: Drone.Plant(crop); затем Drone.MoveForward();"
            }
        },
        new()
        {
            Id = "level-19", Title = "План посадки", Stage = 4, Difficulty = 3, Xp = 200,
            Description = "Агроном составил план: 2 пшеницы и 3 моркови. Хрони его в словаре и выполни точно: ни больше, ни меньше.",
            StarterCode = "// Dictionary: ключ — культура, значение — сколько посадить.\nvar plan = new Dictionary<string, int> { [\"Wheat\"] = 2, [\"Carrot\"] = 3 };\n",
            Goal = Goals.PlantedExactly(new Dictionary<string, int> { ["Wheat"] = 2, ["Carrot"] = 3 },
                "Посадить ровно 2 пшеницы и 3 моркови"),
            OptimalCommands = 10, OptimalEnergy = 15,
            CreateWorld = Map(new[] { "........", ">.......", "........" },
                new MapOptions(Items: Items(("WheatSeed", 5), ("CarrotSeed", 5)))),
            Variants = new[]
            {
                V("Узкое поле", new[] { "......", ">.....", "......" },
                    new MapOptions(Items: Items(("WheatSeed", 5), ("CarrotSeed", 5)))),
                V("Плодородная почва", new[] { "........", ">ff.....", "........" },
                    new MapOptions(Items: Items(("WheatSeed", 5), ("CarrotSeed", 5))))
            },
            Dialog = new[]
            {
                G("Лишние растения — перерасход семян. План нужно выполнить без отклонений."),
                B("Данные отдельно, код отдельно. Измени план — и мне не придётся переписывать программу.")
            },
            Concept = new Concept("Dictionary — словарь",
                "Словарь хранит пары «ключ → значение». foreach по словарю даёт пары: item.Key и item.Value.",
                "var plan = new Dictionary<string, int> { [\"Wheat\"] = 2 };\nforeach (var item in plan)\n{\n    for (int i = 0; i < item.Value; i++)\n        Drone.Plant(item.Key);\n}"),
            Hints = new[]
            {
                "Словарь уже есть. Обойди его: foreach (var item in plan)",
                "Для каждой пары посади item.Value растений культуры item.Key.",
                "Внутри — for (int i = 0; i < item.Value; i++) { Plant(item.Key); MoveForward(); }"
            }
        },

        new()
        {
            Id = "level-23", Title = "Список: копия ряда", Stage = 4, Difficulty = 3, Xp = 210,
            Description = "Повтори верхний ряд на нижнем: те же культуры под теми же клетками. " +
                          "Сначала осмотри ряд и запиши культуры в список, потом вернись по нижнему ряду и посади их. " +
                          "На других полях длина ряда и порядок культур другие.",
            StarterCode = "// List<T> растёт по мере добавления: Add, Count, seen[i].\nvar seen = new List<string>();\n",
            Goal = Goals.RowCopied(0, 1, "Повторить верхний ряд на нижнем"),
            OptimalCommands = 24, OptimalEnergy = 26,
            CreateWorld = Map(new[] { ">WCCWC", "......" },
                new MapOptions(Items: Items(("WheatSeed", 8), ("CarrotSeed", 8)))),
            Variants = new[]
            {
                V("Другой порядок", new[] { ">CWWCW", "......" },
                    new MapOptions(Items: Items(("WheatSeed", 8), ("CarrotSeed", 8)))),
                V("Длинный ряд", new[] { ">WWCWCCW", "........" },
                    new MapOptions(Items: Items(("WheatSeed", 8), ("CarrotSeed", 8))))
            },
            Dialog = new[]
            {
                G("Архив поля повреждён. Восстанови посадки по образцу."),
                B("Сколько клеток в ряду, я заранее не знаю. Массив фиксированной длины тут неудобен.")
            },
            Concept = new Concept("List<T> — список",
                "Список хранит значения по порядку и растёт сам. Add добавляет в конец, Count — сколько элементов, " +
                "нумерация с 0, поэтому последний — list[list.Count - 1].",
                "var seen = new List<string>();\nseen.Add(\"Wheat\");\nfor (int i = seen.Count - 1; i >= 0; i--)\n{\n    Drone.Plant(seen[i]);\n}"),
            Hints = new[]
            {
                "Иди до стены: while (Drone.MoveForward()) и на каждой клетке добавляй Drone.Scan().Crop в список.",
                "Спустись на нижний ряд: TurnRight, MoveForward, TurnRight.",
                "Обратно ты идёшь с конца, поэтому читай список с конца: от seen.Count - 1 до 0."
            }
        },
        new()
        {
            Id = "level-24", Title = "Чего не хватает", Stage = 4, Difficulty = 3, Xp = 220,
            Description = "В коллекции станции должны быть пшеница, морковь, картофель и кукуруза. " +
                          "Часть уже растёт в верхнем ряду. Осмотри его и посади в нижнем ряду по одному растению каждой " +
                          "недостающей культуры. На других полях не хватает другого.",
            StarterCode = "// Запомни, что уже растёт, и проверь через seen.Contains(...).\nvar seen = new List<string>();\n",
            Goal = Goals.MissingPlanted(0, 1, new[] { "Wheat", "Carrot", "Potato", "Corn" },
                "Посадить только недостающие культуры"),
            OptimalCommands = 18, OptimalEnergy = 17,
            CreateWorld = Map(new[] { ">w.c..", "......" },
                new MapOptions(Items: Items(("WheatSeed", 2), ("CarrotSeed", 2), ("PotatoSeed", 2), ("CornSeed", 2)))),
            Variants = new[]
            {
                V("Не хватает зерна", new[] { ">.cp..", "......" },
                    new MapOptions(Items: Items(("WheatSeed", 2), ("CarrotSeed", 2), ("PotatoSeed", 2), ("CornSeed", 2)))),
                V("Не хватает одной", new[] { ">kwp..", "......" },
                    new MapOptions(Items: Items(("WheatSeed", 2), ("CarrotSeed", 2), ("PotatoSeed", 2), ("CornSeed", 2))))
            },
            Dialog = new[]
            {
                G("Коллекция семян неполная. Дубликаты не нужны."),
                B("Значит, сначала запоминаю, что есть, а потом спрашиваю список про каждую культуру.")
            },
            Concept = new Concept("Contains — есть ли в списке",
                "Contains отвечает true, если значение уже есть в списке. С ! получается «ещё нет».",
                "if (!seen.Contains(\"Corn\"))\n{\n    Drone.Plant(\"Corn\");\n}"),
            Hints = new[]
            {
                "Осмотри верхний ряд до стены и добавляй в список cell.Crop, если он не null.",
                "Перейди на нижний ряд и переберите четыре культуры в foreach.",
                "if (!seen.Contains(crop)) { Drone.Plant(crop); Drone.MoveForward(); }"
            }
        },

        // ======================= Этап 5. Методы =======================
        new()
        {
            Id = "level-20", Title = "Свой метод", Stage = 5, Difficulty = 3, Xp = 220,
            Description = "Три ряда спелой пшеницы. Не копируй код три раза — напиши метод HarvestRow и вызови его для каждого ряда. Между рядами нужно развернуться.",
            StarterCode = "// Метод — именованный набор команд. Вызывай его, когда нужно.\nvoid HarvestRow(int length)\n{\n    for (int i = 0; i < length; i++)\n    {\n        if (Drone.CanHarvest())\n        {\n            Drone.Harvest();\n        }\n        Drone.MoveForward();\n    }\n}\n\nHarvestRow(5);\n",
            Goal = Goals.ClearRipe("Собрать урожай со всех трёх рядов"),
            OptimalCommands = 35, OptimalEnergy = 43,
            CreateWorld = Map(new[]
            {
                "........", ">WWWW...", "........", ".WWWW...", "........", ".WWWW...", "........"
            }, new MapOptions(Energy: 100)),
            Variants = new[]
            {
                V("Ростки в рядах", new[]
                {
                    "........", ">WwWW...", "........", ".wWWW...", "........", ".WWwW...", "........"
                }, new MapOptions(Energy: 100)),
                V("Другие ростки", new[]
                {
                    "........", ">wWWW...", "........", ".WWWw...", "........", ".WwWW...", "........"
                }, new MapOptions(Energy: 100))
            },
            Dialog = new[]
            {
                B("Три ряда. Один и тот же код три раза… Я же не копировальная машина."),
                G("Вынеси повторяющуюся работу в метод. Дай ему имя и вызывай. Параметр length — сколько клеток пройти.")
            },
            Concept = new Concept("Методы и параметры",
                "Метод объединяет команды под одним именем. Параметры в скобках — данные, которые передают при вызове. void значит «ничего не возвращает».",
                "void HarvestRow(int length)\n{\n    for (int i = 0; i < length; i++) { ... }\n}\n\nHarvestRow(5);"),
            Hints = new[]
            {
                "Метод уже написан: он проходит 5 клеток вдоль ряда и собирает спелое.",
                "Между рядами: TurnRight, два шага, TurnRight — и робот встанет лицом на запад на следующем ряду.",
                "Третий ряд идёт на восток: разворот TurnLeft, два шага, TurnLeft. Затем снова HarvestRow(5)."
            }
        },
        new()
        {
            Id = "level-21", Title = "Метод с возвратом", Stage = 5, Difficulty = 3, Xp = 230,
            Description = "Нужно ровно 4 спелых растения (пшеница и морковь), а ростки трогать нельзя. Напиши метод, который собирает на клетке растение и возвращает, сколько собрал.",
            StarterCode = "// Метод может вернуть значение: return.\nint HarvestHere()\n{\n    // TODO: если можно собрать — собери и верни 1, иначе верни 0\n    return 0;\n}\n\nint total = 0;\n",
            Goal = Goals.HarvestExactly(4, "Собрать ровно 4 спелых растения"),
            OptimalCommands = 10, OptimalEnergy = 14,
            CreateWorld = Map(new[] { "........", ">WcCwWC.", "........" }),
            Variants = new[]
            {
                V("Другой порядок", new[] { "........", ">cWCCwW.", "........" }),
                V("Ещё один порядок", new[] { "........", ">WWwcCC.", "........" })
            },
            Dialog = new[]
            {
                B("Я хочу спросить у метода: «ты что-нибудь собрал?» — и получить ответ."),
                G("return возвращает значение вызывающему. Так метод становится не просто набором команд, а функцией.")
            },
            Concept = new Concept("return — возврат значения",
                "Тип перед именем метода (int, bool, string) говорит, что метод вернёт. return завершает метод и отдаёт значение. Его можно присвоить переменной.",
                "int HarvestHere()\n{\n    if (Drone.CanHarvest()) { Drone.Harvest(); return 1; }\n    return 0;\n}\n\ntotal += HarvestHere();"),
            Hints = new[]
            {
                "Метод проверяет CanHarvest(); если да — Harvest() и return 1; иначе return 0.",
                "Основной код: цикл, пока total меньше 4.",
                "Внутри: Drone.MoveForward(); total += HarvestHere();"
            }
        },
        new()
        {
            Id = "level-22", Title = "Метод с параметрами", Stage = 5, Difficulty = 3, Xp = 250,
            Description = "Засей первый ряд пшеницей, а второй морковью. Метод PlantRow(string crop) засевает ряд до стены; осталось вызвать его для обоих рядов. Ширина поля может отличаться.",
            StarterCode = "// Метод с параметром: PlantRow(\"Wheat\") засеет ряд до стены.\nvoid PlantRow(string crop)\n{\n    do\n    {\n        Drone.Plant(crop);\n    }\n    while (Drone.MoveForward());\n}\n\nPlantRow(\"Wheat\");\n",
            Goal = Goals.RowsCrops(new Dictionary<int, string> { [0] = "Wheat", [1] = "Carrot" },
                "Засеять ряд 1 пшеницей, а ряд 2 морковью"),
            OptimalCommands = 31, OptimalEnergy = 41,
            CreateWorld = Map(new[] { ">......", "......." },
                new MapOptions(Energy: 100, Items: Items(("WheatSeed", 8), ("CarrotSeed", 8)))),
            Variants = new[]
            {
                V("Узкое поле", new[] { ">....", "....." },
                    new MapOptions(Energy: 100, Items: Items(("WheatSeed", 8), ("CarrotSeed", 8)))),
                V("Среднее поле", new[] { ">.....", "......" },
                    new MapOptions(Energy: 100, Items: Items(("WheatSeed", 8), ("CarrotSeed", 8))))
            },
            Dialog = new[]
            {
                B("Один метод — разные культуры. Достаточно изменить аргумент."),
                G("Хороший метод универсален: он не знает длины ряда — просто идёт до стены и сажает.")
            },
            Hints = new[]
            {
                "Первый ряд уже засеян вызовом PlantRow(\"Wheat\").",
                "Робот стоит у восточной стены. Спустись на второй ряд: TurnRight, MoveForward, TurnRight.",
                "Теперь он смотрит на запад: вызови PlantRow(\"Carrot\")."
            }
        }
    };
}
