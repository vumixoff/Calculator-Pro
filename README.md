# Calculator Pro

Неофициальная сборка на основе [Калькулятора Windows](https://github.com/microsoft/calculator) с открытым кодом. К обычному калькулятору добавлены новые единицы для конвертера и расчёты на каждый день.

**[Скачать последнюю версию](https://github.com/vumixoff/Calculator-Pro/releases/latest)** (x64, Windows 10 версии 2004 и новее)

<img width="322" height="530" alt="Calculator Pro" src="https://github.com/user-attachments/assets/3f8587f4-4bd7-4d10-9763-16bdc7c2a76b" />
<img width="322" height="530" alt="{63586BC8-D08E-4E8F-9D80-7A4A532E2231}" src="https://github.com/user-attachments/assets/f2f79370-0116-45fe-b1a3-716197b334ce" />
<img width="320" height="530" alt="{7FE55113-F688-4583-8D2D-6AA19E84E74B}" src="https://github.com/user-attachments/assets/93212377-3e62-469c-8ba3-31019b1c50fa" />
<img width="320" height="528" alt="{D96CE438-C1CA-4FFE-9588-4BB4908BE0C9}" src="https://github.com/user-attachments/assets/11074ff9-1422-4ce2-ada1-28739f766011" />
<img width="319" height="526" alt="{AC977C29-971B-4F51-BA10-3A89D27095B6}" src="https://github.com/user-attachments/assets/ae21daa4-1f4b-4f1d-a186-9d364a8d40fc" />
<img width="320" height="532" alt="{E3664BAF-E31B-4089-8F11-88CEB78504F1}" src="https://github.com/user-attachments/assets/66a7c894-e1e2-4cc6-bcf0-98721d3d05d9" />




## Установка
1. Скачайте `CalculatorPro-…-x64-Setup.exe` со [страницы релиза](https://github.com/vumixoff/Calculator-Pro/releases/latest).
2. Запустите его. Приложение подписано самодельным сертификатом, и установщик добавляет его в «Доверенные лица» компьютера, поэтому нужны права администратора.

Обновления можно проверить в приложении: «Настройки» → «Проверить обновления».

## Возможности

### Калькулятор
- Обычный, инженерный и программистский режимы.
- Вычисление даты: разница между датами, прибавление и вычитание дней, месяцев и лет.
- Журнал и память.
- Базовые арифметические действия без потери точности.

### Конвертер
Есть все стандартные величины, а также:
- **Длина:** пикометры, световые годы, астрономические единицы, парсеки, китайские меры (ли, чжан, чи, цунь, фэнь).
- **Площадь:** квадратные дециметры, ары, китайские меры (цин, му, фэнь).
- **Объём:** кубические миллиметры и дециметры, гектолитры, нефтяные, американские и английские баррели.
- **Масса:** микрограммы, граны, центнеры, китайские меры (дань, цзинь, лян, цянь), индийские меры (маунд, сер, тола, маша, ратти).
- **Скорость:** километры в секунду, скорость света.
- **Время:** пикосекунды.
- **Температура:** Ранкин, Реомюр.

> Конвертер валют пока показывает **выдуманные валюты и курсы** («марсианский доллар» и тому подобное): настоящий источник курсов Microsoft в открытый код не входит.

### Расчёты
- Возраст и время до следующего дня рождения.
- Скидки, проценты, разделение счёта.
- ИМТ для любого возраста (для детей и подростков по нормам ВОЗ).
- Кредит и ипотека: аннуитетные и дифференцированные платежи.
- Инвестиции с ежемесячным пополнением.
- НДС и налоги.
- Системы счисления (от 2 до 36).
- Расход топлива.

## Сборка из исходников
Код Calculator Pro находится в ветке [`everyday-calculators`](https://github.com/vumixoff/Calculator-Pro/tree/everyday-calculators).

Что нужно:
- Windows 11 (сборка 22000 или новее).
- [Visual Studio](https://developer.microsoft.com/en-us/windows/downloads) (хватит бесплатной Community) с компонентами «Разработка для универсальной платформы Windows», «Инструменты C++ для UWP» и последним Windows 11 SDK.
- Расширение [XAML Styler](https://marketplace.visualstudio.com/items?itemName=TeamXavalon.XAMLStyler).

```
git clone -b everyday-calculators https://github.com/vumixoff/Calculator-Pro.git
```

Откройте `src\Calculator.slnx` в Visual Studio, соберите и запустите. Устройство проекта описано в [ApplicationArchitecture.md](docs/ApplicationArchitecture.md) (на английском). Для UI-тестов нужен [WinAppDriver](https://github.com/microsoft/WinAppDriver/releases/latest).

## Режим графиков
Графический движок Microsoft закрыт и в репозиторий не входит: вместо него в коде стоит [заглушка](src/GraphingImpl/Mocks), поэтому графики в этой сборке не строятся.

## Диагностические данные
Исходный проект умеет отправлять Microsoft данные об использовании ([заявление о конфиденциальности](https://go.microsoft.com/fwlink/?LinkId=521839)). В сборках для разработки это по умолчанию выключено и включается флагом `SEND_DIAGNOSTICS`.

## Лицензия
© Microsoft Corporation. Код распространяется по [лицензии MIT](LICENSE). Calculator Pro не связан с Microsoft и не поддерживается ею.
