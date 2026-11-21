Папка для внешних портативных утилит (опционально).

Если поместить сюда adwcleaner.exe, программа LEDOVCOMP PC Doctor сможет:
1. Запускать автоматическое антивирусное сканирование на Шаге 1:
   adwcleaner.exe /eula /scan /path "<temp_dir>"
2. Выполнять лечение на Шаге 3 при выборе действия run_adwcleaner_clean:
   adwcleaner.exe /eula /clean /noreboot

Если файл adwcleaner.exe отсутствует, программа штатно использует встроенный эвристический сканер, Defender и механизмы Windows.
