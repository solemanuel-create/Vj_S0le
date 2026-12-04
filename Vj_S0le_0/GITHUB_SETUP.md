# GITHUB_SETUP.md

Instruções para configurar repositório no GitHub e fazer o primeiro push.

> **Estado atual (2026-12-04):** o repositorio `solemanuel-create/Vj_S0le` e o remote `origin` ja existem. O workflow `.github/workflows/ci.yml` executou com sucesso no Windows/.NET 9 em [47332116128](https://github.com/solemanuel-create/Vj_S0le/actions/runs/47332116128). Este documento registra o setup inicial e seus comandos nao devem ser repetidos sem necessidade.

## ✅ Repositório Git Local

**[EXECUTADO]** ✅ Repositório local inicializado
- Commit inicial: `017d2e7` (Phase 0 — Fundação)
- Branch: `main` (alternar de `master`)
- 2,179 linhas de código + documentação

```bash
cd C:\Users\sole8\source\repos\Vj_S0le_0
git log --oneline
# 017d2e7 🎉 Phase 0 — Fundação: Stack, Arquitetura, Documentação e Referências
```

---

## 🚀 Próximos Passos: Push para GitHub

### Opção 1: Repositório Privado (Recomendado para Privacidade)

#### 1.1 Criar repositório no GitHub

```
1. Ir para https://github.com/new
2. Repository name: Vj_S0le_0
3. Description: Plataforma audiovisual modular profissional para VJ, videoarte, videodança, performance, instalações
4. Private: ✅ Sim (ou Público, conforme preferência)
5. Add .gitignore: ✅ Já temos
6. Add license: ✅ GPL v3 (selecionar)
7. Create repository
```

#### 1.2 Adicionar remote e push

```bash
cd C:\Users\sole8\source\repos\Vj_S0le_0

# Adicionar remote (substituir USER por seu usuário GitHub)
git remote add origin https://github.com/USER/Vj_S0le_0.git

# Renomear branch master → main (padrão GitHub)
git branch -M main

# Push com autenticação
git push -u origin main
# Será solicitado: GitHub login (ou Personal Access Token)
```

#### 1.3 Verificar

```bash
git remote -v
# origin  https://github.com/USER/Vj_S0le_0.git (fetch)
# origin  https://github.com/USER/Vj_S0le_0.git (push)
```

---

### Opção 2: Repositório Público (Open Source)

**Mesmas instruções acima, mas:**
- Passo 4: Private: ❌ Não (Público)
- Visibilidade: GitHub, Vjforum, comunidade saberá do projeto

**Vantagens:**
- Comunidade pode contribuir (PRs)
- Visibilidade em comunidades VJ
- Conformidade GPL v3

---

## 🔑 Autenticação GitHub

### Via Personal Access Token (Recomendado)

```bash
# 1. Ir para https://github.com/settings/tokens
# 2. Generate new token (classic)
# 3. Scopes: repo, workflow
# 4. Copy token

# 2. Usar token ao fazer push
git push -u origin main
# Username: seu-usuario-github
# Password: (colar token aqui)
```

### Via SSH (Alternativa)

```bash
# 1. Gerar chave SSH
ssh-keygen -t ed25519 -C "seu-email@github.com"

# 2. Adicionar em https://github.com/settings/keys

# 3. Usar SSH remote
git remote set-url origin git@github.com:USER/Vj_S0le_0.git
git push -u origin main
```

### Via Git Credential Manager (Windows)

Visual Studio 2026 pode usar Git Credential Manager automaticamente.

---

## 📋 Checklist GitHub Setup

- [ ] Repositório criado no GitHub (privado ou público)
- [ ] Remote adicionado: `git remote add origin`
- [ ] Branch renomeado para `main`
- [ ] Token ou SSH configurado
- [ ] Primeiro push bem-sucedido: `git push -u origin main`
- [ ] Verificar https://github.com/USER/Vj_S0le_0
- [ ] LICENSE (GPL v3) presente
- [ ] README.md visível
- [ ] PHASE0_SUMMARY.md visível

---

## 🔄 Fluxo Git para Próximas Fases

Após push inicial (Phase 0):

```bash
# Phase 1 — Criar branch de feature
git checkout -b feature/phase-1-motor-basico
git add .
git commit -m "🚀 Phase 1: Janela WPF + OpenGL viewport + Main Loop

- Janela WPF com SharpGL.WPF RenderControl
- Main Loop a 60±2 FPS
- FPS counter + console logging
- IModule interface + ModuleManager
- Isolamento de falhas

[EXECUTADO] Build, teste 1 minuto, vazamento OK"

# Push da branch
git push -u origin feature/phase-1-motor-basico

# Depois: PR → Review → Merge para main
```

---

## 🌳 Branch Strategy

```
main (stable)
├─ feature/phase-1-motor-basico → PR → Merge
├─ feature/phase-2-projetos → PR → Merge
├─ feature/phase-3-sistema-visual → PR → Merge
└─ ...
```

**Regras:**
- Nada em main sem PR + aprovação
- Cada fase = feature branch separada
- Commit messages com `[EXECUTADO]`, `[ESCRITO]`, `[SUPOSTO]`
- Build deve passar antes de merge

---

## 📞 Próximos Passos

1. **Criar repositório no GitHub** (privado ou público)
2. **Executar comandos de push**
3. **Verificar:**
   ```bash
   git log --oneline
   git remote -v
   # Verificar no navegador: https://github.com/USER/Vj_S0le_0
   ```
4. **Atualizar AI_HANDOFF.md** com URL do repositório
5. **Iniciar Phase 1 — Motor Básico**

---

**Última atualização:** 2026-12-03  
**Responsável:** @sole87

Próximo: **Phase 1 após push bem-sucedido** ✅
