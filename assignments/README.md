# Assignments

Everyone pushes their assignment work into this folder, each in a folder of their own.
That way every branch only adds files under `assignments/<your-name>/`, and nobody's work
touches the course code or anyone else's folder.

## Layout

```
assignments/
  <your-name>/
    assignment-1/
      README.md        what you built, how to run it, what you found
      ...              your project (a .csproj, Program.cs, and so on)
    assignment-2/
      ...
```

Use your first name in lowercase, with no spaces (for example `priya` or `ahmed-khan`).
Use the same name for your folder and your branch.

## How to submit

1. Get the latest `main`:
   ```
   git checkout main
   git pull
   ```
2. Make your branch:
   ```
   git checkout -b <your-name>-assignment-1
   ```
3. Create `assignments/<your-name>/assignment-1/` and build your project there.
   Copy any code you need from `session-3-ichatclient-api/` into your folder. Don't edit the course folders.
4. Add a `README.md` in your assignment folder: what it does, how to run it, and one thing you learned.
5. Commit and push:
   ```
   git add assignments/<your-name>
   git commit -m "<your-name>: assignment 1"
   git push -u origin <your-name>-assignment-1
   ```

## Rules

- Only change files inside `assignments/<your-name>/`.
- Never commit API keys or tokens. Keep them in `.env` or in environment variables; `.env` is already in `.gitignore`.
- Don't commit `bin/` or `obj/`. They are ignored already.
