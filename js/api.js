/* =============================================
   NEXORA — Integração com a API REST (.NET)
   ---------------------------------------------
   Quando window.NEXORA_API_URL (js/api-config.js) tem um endereço,
   o site deixa de usar os dados de demonstração do navegador e passa
   a falar com a API ASP.NET Core: login com JWT, catálogo, matrícula,
   progresso, cursos do professor e perfil.
   Com o endereço vazio, o site continua funcionando como antes
   (modo demonstração), por exemplo no GitHub Pages.
   ============================================= */
(function () {
  const API = (window.NEXORA_API_URL || '').trim().replace(/\/$/, '');
  window.NEXORA_MODO_API = !!API;
  if (!API) return;

  const TOKEN_KEY = 'nexora_token';
  const TIPO_PARA_SITE = { Video: 'video', Projeto: 'project', Quiz: 'quiz', Texto: 'video' };
  const TIPO_PARA_API  = { video: 'Video', project: 'Projeto', quiz: 'Quiz' };
  /* aulaIds[cursoId][ordem] = id real da aula na API */
  let aulaIds = {};

  /* ---------- HTTP ---------- */
  async function chamar(metodo, caminho, corpo) {
    const headers = { 'Accept': 'application/json' };
    const token = sessionStorage.getItem(TOKEN_KEY);
    if (token) headers['Authorization'] = 'Bearer ' + token;
    if (corpo !== undefined) headers['Content-Type'] = 'application/json';

    let resp;
    try {
      resp = await fetch(API + caminho, { method: metodo, headers, body: corpo !== undefined ? JSON.stringify(corpo) : undefined });
    } catch {
      throw new Error('Não foi possível conectar ao servidor da Nexora.');
    }

    if (resp.status === 401 && token) {
      sessionStorage.removeItem(TOKEN_KEY);
      clearSession();
      currentView = 'login';
      render();
      throw new Error('Sua sessão expirou. Entre novamente.');
    }
    if (resp.status === 204) return null;

    const dados = await resp.json().catch(() => null);
    if (!resp.ok) {
      const erros = dados && dados.errors ? Object.values(dados.errors).flat().join(' ') : '';
      throw new Error((dados && dados.title && !erros ? dados.title : erros) || 'Não foi possível concluir a operação.');
    }
    return dados;
  }

  /* ---------- Conversão API -> formato usado pelas telas ---------- */
  function usuarioParaSite(u) {
    return {
      id: u.id, name: u.nome, email: u.email,
      role: u.papel === 'Aluno' ? 'student' : 'teacher',
      papel: u.papel, bio: u.bio || '', color: (u.cor || '#6d28d9').trim(),
      joined: (u.criadoEm || '').slice(0, 10)
    };
  }

  function cursoParaSite(c) {
    aulaIds[c.id] = {};
    const lessons = (c.aulas || []).map(a => {
      aulaIds[c.id][a.ordem] = a.id;
      return { id: a.ordem, title: a.titulo, duration: a.duracaoMin + 'min', type: TIPO_PARA_SITE[a.tipo] || 'video' };
    });
    return {
      id: c.id, teacherId: c.professorId, title: c.titulo, description: c.descricao,
      category: c.categoria, level: c.nivel, price: Number(c.preco), rating: Number(c.avaliacaoMedia),
      studentsCount: c.totalAlunos, thumb: c.miniatura, duration: c.cargaHoraria || '—',
      lessonsCount: c.totalAulas, status: c.status, lessons
    };
  }

  function ordemDaAula(cursoId, aulaId) {
    const mapa = aulaIds[cursoId] || {};
    const achou = Object.keys(mapa).find(ordem => mapa[ordem] === aulaId);
    return achou ? Number(achou) : null;
  }

  /** Baixa tudo o que o usuário logado precisa e monta o DB em memória. */
  async function carregarDados() {
    const eu = currentUser;
    const sync = await chamar('GET', '/api/sync');

    aulaIds = {};
    const cursos = sync.cursos.map(cursoParaSite);
    const usuarios = sync.professores.map(usuarioParaSite);
    if (eu && !usuarios.some(u => u.id === eu.id)) usuarios.push(eu);

    let matriculas = sync.matriculas.map(m => ({
      userId: eu.id, courseId: m.cursoId, enrolledAt: m.matriculadoEm.slice(0, 10), progress: m.progresso
    }));
    const concluidas = sync.aulasConcluidas
      .map(a => `${eu.id}_${a.cursoId}_${ordemDaAula(a.cursoId, a.aulaId)}`);

    if (eu && eu.role === 'teacher') {
      // O painel do professor precisa dos alunos dos seus cursos.
      const alunos = await chamar('GET', '/api/professor/alunos');
      matriculas = alunos.map(a => ({
        userId: a.alunoId, courseId: a.cursoId, enrolledAt: a.matriculadoEm.slice(0, 10), progress: a.progresso
      }));
      alunos.forEach(a => {
        if (!usuarios.some(u => u.id === a.alunoId))
          usuarios.push({ id: a.alunoId, name: a.nome, email: a.email, role: 'student', color: (a.cor || '#6366f1').trim(), bio: '' });
      });
    }

    DB.courses = cursos;
    DB.users = usuarios;
    DB.enrollments = matriculas;
    DB.completedLessons = concluidas;
  }

  async function entrar(resposta) {
    sessionStorage.setItem(TOKEN_KEY, resposta.token);
    saveSession(usuarioParaSite(resposta.usuario));
    await carregarDados();
  }

  function cursoParaApi(data) {
    return {
      titulo: data.title,
      descricao: data.description,
      categoria: data.category,
      nivel: data.level,
      preco: data.price,
      miniatura: data.thumb,
      cargaHoraria: data.duration && data.duration !== '—' ? data.duration : null,
      publicar: true,
      aulas: data.lessons.map(l => ({
        titulo: l.title,
        tipo: TIPO_PARA_API[l.type] || 'Video',
        duracaoMin: parseInt(String(l.duration).replace(/\D/g, ''), 10) || 0
      }))
    };
  }

  /* ---------- Substitui a camada de dados (antes do app.js iniciar) ---------- */
  window.initFirestore = async function () {
    try {
      const s = sessionStorage.getItem('nexora_session');
      if (s && sessionStorage.getItem(TOKEN_KEY)) {
        currentUser = JSON.parse(s);
        await carregarDados();
      } else {
        sessionStorage.removeItem('nexora_session');
      }
    } catch (e) {
      console.error('[Nexora] API:', e.message);
    }
  };

  /* ---------- Substitui as ações das telas (depois do app.js carregar) ---------- */
  document.addEventListener('DOMContentLoaded', function () {

    window.doLogin = async function () {
      const email = document.getElementById('login-email')?.value.trim();
      const senha = document.getElementById('login-password')?.value;
      if (!email || !senha) { showNotification('Preencha e-mail e senha.', 'error'); return; }
      try {
        const resposta = await chamar('POST', '/api/auth/login', { email, senha });
        await entrar(resposta);
        showNotification(`Bem-vindo(a), ${firstName(currentUser.name)}!`, 'success');
        navigate(currentUser.role === 'teacher' ? 'teacher/dashboard' : 'student/dashboard');
      } catch (e) { showNotification(e.message, 'error'); }
    };

    window.doRegister = async function () {
      const nome  = document.getElementById('reg-name')?.value.trim();
      const email = document.getElementById('reg-email')?.value.trim();
      const senha = document.getElementById('reg-password')?.value;
      const conf  = document.getElementById('reg-confirm')?.value;
      const role  = document.getElementById('reg-role')?.value || 'student';
      if (!nome || !email || !senha) { showNotification('Preencha todos os campos.', 'error'); return; }
      if (senha.length < 8) { showNotification('A senha deve ter ao menos 8 caracteres.', 'error'); return; }
      if (senha !== conf) { showNotification('As senhas não coincidem.', 'error'); return; }
      try {
        const resposta = await chamar('POST', '/api/auth/registrar',
          { nome, email, senha, papel: role === 'teacher' ? 'Professor' : 'Aluno' });
        await entrar(resposta);
        showNotification(`Conta criada! Bem-vindo(a), ${nome.split(' ')[0]}!`, 'success');
        navigate(role === 'teacher' ? 'teacher/dashboard' : 'student/dashboard');
      } catch (e) { showNotification(e.message, 'error'); }
    };

    window.enrollInCourse = async function (courseId) {
      try {
        await chamar('POST', '/api/matriculas', { cursoId: courseId, metodo: 'Pix' });
        await carregarDados();
        showNotification('Matrícula realizada com sucesso! 🎉', 'success');
        closeModal();
        navigate('student/my-courses');
      } catch (e) { showNotification(e.message, 'error'); }
    };

    window.completeLesson = async function (courseId, lessonId) {
      const aulaId = (aulaIds[courseId] || {})[lessonId];
      if (!aulaId) { showNotification('Aula não encontrada.', 'error'); return; }
      try {
        const p = await chamar('POST', '/api/progresso', { aulaId });
        const chave = `${currentUser.id}_${courseId}_${lessonId}`;
        if (!DB.completedLessons.includes(chave)) DB.completedLessons.push(chave);
        const m = DB.enrollments.find(e => e.userId === currentUser.id && e.courseId === courseId);
        if (m) m.progress = p.progresso;
        showNotification(p.certificadoCodigo
          ? `🏆 Curso concluído! Certificado ${p.certificadoCodigo}`
          : 'Aula marcada como concluída! ✅', 'success');
        navigate('student/lesson', { courseId, lessonId });
      } catch (e) { showNotification(e.message, 'error'); }
    };

    window.saveCourse = async function () {
      const title = document.getElementById('cf-title').value.trim();
      const desc  = document.getElementById('cf-desc').value.trim();
      if (!title || !desc) { showNotification('Preencha título e descrição.', 'error'); return; }
      if (lessonDrafts.some(l => !l.title.trim())) { showNotification('Preencha o título de todas as aulas.', 'error'); return; }
      const data = {
        title, description: desc,
        category: document.getElementById('cf-category').value,
        level:    document.getElementById('cf-level').value,
        price:    parseFloat(document.getElementById('cf-price').value) || 0,
        duration: document.getElementById('cf-duration').value || '—',
        thumb:    document.getElementById('cf-thumb').value,
        lessons:  lessonDrafts.map(l => ({ title: l.title, duration: l.duration, type: l.type }))
      };
      try {
        if (editingCourseId) await chamar('PUT', `/api/cursos/${editingCourseId}`, cursoParaApi(data));
        else await chamar('POST', '/api/cursos', cursoParaApi(data));
        await carregarDados();
        showNotification(editingCourseId ? 'Curso atualizado com sucesso! ✅' : 'Curso publicado com sucesso! 🚀', 'success');
        closeModal();
        navigate('teacher/courses');
      } catch (e) { showNotification(e.message, 'error'); }
    };

    window.doDeleteCourse = async function (courseId) {
      try {
        const r = await chamar('DELETE', `/api/cursos/${courseId}`);
        await carregarDados();
        showNotification(r && r.arquivado
          ? 'O curso tem alunos, então foi arquivado: saiu do catálogo, mas quem comprou mantém o acesso.'
          : 'Curso excluído.', 'info');
        closeModal();
        navigate('teacher/courses');
      } catch (e) { showNotification(e.message, 'error'); }
    };

    window.saveProfile = async function () {
      const nome = document.getElementById('pf-name').value.trim();
      const bio  = document.getElementById('pf-bio').value.trim();
      if (!nome) { showNotification('O nome é obrigatório.', 'error'); return; }
      try {
        const u = await chamar('PUT', '/api/usuarios/me', { nome, bio });
        saveSession(usuarioParaSite(u));
        const i = DB.users.findIndex(x => x.id === u.id);
        if (i >= 0) DB.users[i] = currentUser;
        showNotification('Perfil atualizado! ✅', 'success');
        closeModal();
        navigate(currentView);
      } catch (e) { showNotification(e.message, 'error'); }
    };

    const sairOriginal = window.logout;
    window.logout = function () {
      sessionStorage.removeItem(TOKEN_KEY);
      sairOriginal();
    };

    console.log('[Nexora] Conectado à API em', API);
  });
})();
