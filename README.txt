FRAKTURA 0.4 – lokální hratelný prototyp

Spuštění: otevřete index.html v moderním prohlížeči.
Hra je pro dva hráče na jednom zařízení (hot-seat); zatím není online multiplayer ani turnajový server.

Novinky:
- Každá karta v balíčku a ruce má unikátní instanceId; každý časový projev má unikátní ID odvozené z instance a období.
- Ukotvení je samostatná karta Časová kotva za 3 energie. Vyžaduje vlastní vhodný projev.
- Ruční útoky odstraněny. Po dokončení tahu druhého hráče se vyhodnotí automatický souboj ve všech obdobích.
- Kliknutím na vlastní projev a šipkami nahoru/dolů lze měnit pořadí párování v dané linii.
- Všechna poškození se počítají ze společného snímku bojiště, časový kolaps následuje až poté.
- Nově vyložené projevy se dané kolo neúčastní boje. Nespárované připravené projevy udeří do stability za 1.

Poznámky k testování:
- Karta Časová kotva se může objevit v ruce až při dobírání; v balíčku je jedna kopie.
- Volba cíle pro kotvu a paradox používá pro jednoduchost dialog prohlížeče.
- Prototyp neobsahuje online synchronizaci, perzistenci ani turnaje.
