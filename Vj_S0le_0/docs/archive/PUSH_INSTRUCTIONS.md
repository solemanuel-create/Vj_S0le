# PUSH_INSTRUCTIONS.md

## 🔐 Autenticação GitHub — Instruções Interativas

Você precisa se autenticar no GitHub para fazer push. Escolha uma opção:

---

## ✅ Opção 1: GitHub CLI (Recomendado - Mais Fácil)

### Passo 1: Instalar GitHub CLI

```powershell
# Via Windows Package Manager
winget install GitHub.cli

# Ou baixar diretamente
# https://github.com/cli/cli/releases
```

### Passo 2: Autenticar

```powershell
gh auth login

# Seguir prompts:
# 1. What account do you want to log into? > GitHub.com
# 2. What is your preferred protocol for Git operations? > HTTPS
# 3. Authenticate Git with your GitHub credentials? > Y
# 4. How would you like to authenticate GitHub CLI? > Web browser
# (abre browser automaticamente)
```

### Passo 3: Fazer Push

```powershell
cd C:\Users\sole8\source\repos\Vj_S0le_0
git push -u origin main
```

**Esperado:**
```
Enumerating objects: 60, done.
Counting objects: 100% (60/60), done.
Delta compression using up to 8 threads
Compressing objects: 100% (45/45), done.
Writing objects: 100% (60/60), 150.23 KiB | 1.5 MiB/s, done.
Total 60 (delta 0), reused 0 (delta 0), reused pack 0
To https://github.com/solemanuel-create/Vj_S0le_0.git
 * [new branch]      main -> main
branch 'main' set up to track 'origin/main'.
```

---

## 🔑 Opção 2: Personal Access Token (Alternativa)

### Passo 1: Criar Token

1. Ir para: https://github.com/settings/tokens/new
2. Preencher:
   - **Token name:** `Vj_S0le_0-Push`
   - **Expiration:** 90 days (ou conforme preferência)
   - **Scopes:** Selecionar `repo` (acesso ao repositório)
3. Copiar token (você verá apenas uma vez!)

### Passo 2: Usar Token para Push

```powershell
cd C:\Users\sole8\source\repos\Vj_S0le_0

# Git pedirá credenciais
git push -u origin main

# Quando solicitar:
# Username: solemanuel-create
# Password: (colar o token aqui)
```

**Esperado:** Mesmo output do Passo 3 da Opção 1

### Passo 3: Salvar Token (Opcional)

Para evitar digitar token novamente:

```powershell
# Windows: Git Credential Manager já está configurado
# Token será armazenado automaticamente

# Para verificar:
git credential approve
# host=github.com
# protocol=https
# username=solemanuel-create
# password=SEU_TOKEN_AQUI
# (Ctrl+D para sair)
```

---

## 🚀 Resumo dos Comandos

```powershell
# 1. Instalar gh (GitHub CLI) OU criar Personal Access Token
# (Escolher Opção 1 ou Opção 2 acima)

# 2. Autenticar (gh auth login OU digitar credenciais)

# 3. Fazer push
cd C:\Users\sole8\source\repos\Vj_S0le_0
git push -u origin main

# 4. Verificar no GitHub
# https://github.com/solemanuel-create/Vj_S0le_0
```

---

## ✔️ Checklist Pós-Push

Após push bem-sucedido:

- [ ] Ir para https://github.com/solemanuel-create/Vj_S0le_0
- [ ] Verificar commit `017d2e7` ("Phase 0 — Fundação...")
- [ ] Verificar arquivos:
  - [ ] README.md visível
  - [ ] PHASE0_SUMMARY.md visível
  - [ ] REFERENCES.md visível
  - [ ] LICENSE (GPL v3) presente
- [ ] Branches: `main` ativa
- [ ] Commits: 1 (Phase 0)

---

## 🔄 Próximos Passos Após Push

```powershell
# 1. Verificar remote
git remote -v
# origin  https://github.com/solemanuel-create/Vj_S0le_0.git (fetch)
# origin  https://github.com/solemanuel-create/Vj_S0le_0.git (push)

# 2. Criar branch de Phase 1
git checkout -b feature/phase-1-motor-basico

# 3. Iniciar Phase 1 — Motor Básico
# (Ver PHASE1_PLAN.md)
```

---

## ❓ Troubleshooting

| Problema | Solução |
|----------|---------|
| **"fatal: Cannot prompt..."** | Use `gh auth login` OU Personal Access Token |
| **"Authentication failed"** | Verificar username/token, re-criar token se necessário |
| **"Repository not found"** | Verificar URL: https://github.com/solemanuel-create/Vj_S0le_0 |
| **"Permission denied"** | Token pode estar expirado ou ter scopes insuficientes |

---

## 📞 Próximo Passo

**Escolha uma opção acima e execute o push!** ✅

Depois: Iniciar **Phase 1 — Motor Básico** (ver [PHASE1_PLAN.md](./PHASE1_PLAN.md))

---

*Instruções criadas: 2026-12-03*  
*Atualizar após push bem-sucedido*
