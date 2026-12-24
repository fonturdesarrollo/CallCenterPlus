---
name: publish
description: Publica CallCenterPlus en Release a la carpeta CallCenterPlus del Escritorio, lista para copiar al servidor IIS, sin el appsettings.json local. Solo cuando el usuario escribe /publish.
disable-model-invocation: true
---

# Publicar CallCenterPlus al Escritorio

Genera la versión para producción en `~/Desktop/CallCenterPlus`, igual que el
perfil de carpeta de Visual Studio (Release, dependiente del runtime de .NET,
con `web.config` para IIS). No hace commit, push ni despliega nada: solo deja
la carpeta lista para copiar al servidor.

Responde al usuario en español.

## 1. Revisar qué se va a publicar

Trabaja en la carpeta principal del repo (la que contiene
`CallCenterPlus/CallCenterPlus.csproj`), no en un worktree:

```bash
cd "$(git rev-parse --show-toplevel)"
git branch --show-current
git log --oneline -1
git status --porcelain
```

- Si la rama no es `develop`, o `git status --porcelain` muestra cambios,
  **detente y pregunta** al usuario si quiere publicar igual. Dile la rama y
  los archivos cambiados. Lo que no está en un commit también se publicaría.
- Anota el commit (hash y mensaje) para el resumen final.

## 2. Preparar la carpeta de salida

La salida es `~/Desktop/CallCenterPlus`.

- Si no existe, sigue.
- Si existe y contiene `CallCenterPlus.dll` y `web.config`, es una publicación
  anterior: bórrala entera para no dejar archivos viejos
  (`rm -rf ~/Desktop/CallCenterPlus`).
- Si existe pero **no** parece una publicación anterior, **detente y pregunta**
  antes de borrar nada.

## 3. Publicar

El SDK de .NET 10 está en `~/.dotnet`, que debe ir primero en el PATH:

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet publish CallCenterPlus/CallCenterPlus.csproj -c Release -o ~/Desktop/CallCenterPlus -nologo -v q
```

Si falla, muestra el error al usuario y detente. No intentes arreglar el
código por tu cuenta.

## 4. Quitar la configuración local

El `appsettings.json` local apunta a la base de Docker (`localhost,1434`).
Si llegara al servidor, sobrescribiría la configuración de producción.

```bash
rm -f ~/Desktop/CallCenterPlus/appsettings.json ~/Desktop/CallCenterPlus/appsettings.Development.json
rm -rf ~/Desktop/CallCenterPlus/App_Data
```

`App_Data` guarda las claves de Data Protection de cada máquina. Hoy no se
publica, pero se borra por si acaso: el servidor tiene las suyas.

## 5. Verificar

```bash
ls ~/Desktop/CallCenterPlus/CallCenterPlus.dll ~/Desktop/CallCenterPlus/web.config
ls ~/Desktop/CallCenterPlus/appsettings*.json
du -sh ~/Desktop/CallCenterPlus
```

Deben existir `CallCenterPlus.dll` y `web.config`, y el único `appsettings`
que debe quedar es `appsettings.example.json`. Si algo no cuadra, dilo.

## 6. Resumen para el usuario

Dile, en pocas líneas:

- La ruta `/Users/carlos/Desktop/CallCenterPlus`, el tamaño, y la rama y el
  commit publicados.
- Que la carpeta **no trae `appsettings.json`**: debe conservar el que ya está
  en el servidor.
- Para instalar: detener el sitio o el pool de aplicaciones en IIS, copiar el
  contenido sobre la carpeta del sitio y volver a iniciarlo.
- **Scripts de base de datos:** lista los archivos `.sql` de la carpeta `sql/`
  y recuérdale que se ejecutan en orden en producción **antes** de copiar la
  nueva versión (ver `sql/README.md`). Todos se pueden volver a ejecutar sin
  dañar datos. Si `git diff --name-only origin/master -- sql/` muestra
  scripts, señálalos como los nuevos desde la última versión en `master`.
