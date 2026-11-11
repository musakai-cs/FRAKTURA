# FRAKTURA 0.8.0 · Online aréna

## Spuštění

Potřebuješ Node.js 22 nebo novější. Po rozbalení ZIP otevři terminál ve složce se souborem `server.js` a spusť:

```sh
node server.js
```

Potom otevři [http://localhost:8080](http://localhost:8080). Instalace balíčků není potřeba. Pro test na jednom počítači použij běžné a anonymní okno, aby každý hráč měl vlastní relaci.

## Hra na dvou zařízeních

Na stejné síti otevřete oba adresu hostitelského počítače, například `http://192.168.1.20:8080`. Pokud systém blokuje příchozí spojení, povol port 8080 pro místní síť. Soukromý odkaz zkopíruj až po otevření hry přes adresu, která je dostupná oběma hráčům. Adresa `localhost` funguje pouze na zařízení, které server spustilo.

Pro hru přes internet musí být stejný Node.js server nasazený na veřejně dostupné adrese přes HTTPS. Hosting musí podporovat běžící proces Node.js. Server převezme číslo portu z proměnné `PORT`, pokud ji hosting nastaví.

## Lobby a průběh zápasu

- Zadej přezdívku. Náhodný zápas tě spojí s dalším hráčem čekajícím ve frontě na stejném serveru.
- U soukromého zápasu vytvoř místnost a pošli vygenerovaný odkaz soupeři. Hra začne po jeho připojení.
- Po obnovení stránky se stejná karta prohlížeče znovu připojí. Volba **Opustit zápas** uzavře místnost pro oba hráče.
- Po společném vyhodnocení může kterýkoli hráč spustit další kolo.

Místnosti a rozehrané zápasy jsou v paměti procesu. Restart serveru je ukončí a neaktivní místnosti po šesti hodinách vyprší. Přezdívka platí pro daný zápas.

## Zdrojové soubory

`server.js` spravuje lobby, frontu a pravidla zápasu. `public/game.js` obsahuje herní pravidla a vykreslení bojiště. `public/online.js` propojuje rozhraní se serverem přes HTTP. Server ověřuje pořadí tahů, platnost akcí a každému hráči posílá jen jeho vlastní ruku.
