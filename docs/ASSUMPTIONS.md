
# Przyjęte decyzje produktowe

1. Start aplikacji rozpoczyna 30-minutowy cykl bez dodatkowego kliknięcia.
2. `Trening teraz` rozpoczyna przygotowanie przed sesją.
3. Przygotowanie trwa domyślnie 60 s (15–180 s); przejście między ćwiczeniami 15 s (5–60 s).
4. W GetReady można pominąć timer przyciskiem `Zacznij teraz`.
5. Snooze jest dostępny tylko po nadejściu planowanej przerwy, nie w dowolnym momencie cyklu.
6. Domyślnie snooze trwa 10 minut i można użyć go 2 razy na cykl.
7. Każde użycie snooze jest zapisywane.
8. Standardowa sesja ma 4 około minutowe ćwiczenia.
9. Kliknięcie `Gotowe / następne` kończy timer ćwiczenia wcześniej i zalicza je, zamiast oznaczać jako pominięte.
10. Pierwszy krok główny zmienia focus względem ostatniej ukończonej sesji z 24 godzin, gdy istnieje alternatywa.
11. Ruchy circulation mogą występować częściej niż główny focus.
12. Ustawiona trudność jest limitem maksymalnym.
13. Ćwiczenia na podłodze są domyślnie wyłączone, ale można je włączyć.
14. `X` chowa program do traya. `Wyjdź` w trayu kończy proces.
15. Autostart uruchamia program cicho w trayu, lecz timer od razu zaczyna działać.
16. Historia i ustawienia są lokalne; brak telemetryki.
17. `profile_id` jest przygotowaniem pod lokalne profile w przyszłości, nie konta internetowe.
18. Baza jest backupowana raz dziennie; trzymane jest 7 ostatnich kopii.
19. Dark mode jest jedynym motywem.
20. Animacje ćwiczeń są własne, aby uniknąć hotlinkowania, znikających URL-i i niejasnych licencji.
21. Katalog zawiera 36 ćwiczeń i 36 GIF-ów. Wzorzec ruchu służy doborowi i statystykom, a nie pomiarowi pracy mięśni.
22. Scheduler uwzględnia ukończone ćwiczenia z ostatnich 24 godzin niezależnie od statusu sesji. Waga wynosi 1, 2 lub 3 według trudności ćwiczenia.
23. Kopia wzorca i trudności pozostaje w historii; starsze rekordy korzystają z katalogu, a nieznane klucze pozostają widoczne.
24. Historia obejmuje tydzień kalendarzowy lub 30 dat. Statystyki wzorców obejmują przerwane sesje; minuty ruchu dotyczą ukończonych sesji.
