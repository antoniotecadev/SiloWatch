// Tipos das respostas da API .NET (os nomes seguem o JSON, em camelCase).

export type Perfil = "Administrador" | "Director" | "Gestor" | "Operador" | "Tecnico";
export type EstadoSilo = "SemDados" | "Normal" | "Atencao" | "Critico";
export type EstadoSensor = "SemDados" | "Normal" | "Atencao" | "Critico" | "Avariado";
export type EstadoLigacao = "NuncaLigou" | "Online" | "SemLigacao";
export type Severidade = "Atencao" | "Critico";
export type Categoria = "Operacional" | "Tecnico";
export type EstadoAlerta = "Novo" | "Reconhecido" | "EmTratamento" | "Resolvido";
export type TipoAccao = "Arejamento" | "Transilagem" | "Escoamento" | "Inspeccao" | "Outra";

export interface UnidadeAcesso {
  id: string;
  nome: string;
}

export interface Utilizador {
  id: string;
  nome: string;
  email: string;
  perfil: Perfil;
  telefone: string | null;
  activo: boolean;
  veTodasAsUnidades: boolean;
  unidades: UnidadeAcesso[];
}

// ---------- Painel (RF-28) ----------

export interface PainelSilo {
  id: string;
  codigo: string;
  tipoGrao: string;
  capacidadeToneladas: number;
  estado: EstadoSilo;
  indiceRisco: number;
  diasAteCritico: number | null;
  totalSensores: number;
  sensoresAtencao: number;
  sensoresCriticos: number;
  sensoresAvariados: number;
  alertasAbertos: number;
  alertasCriticos: number;
  semComunicacao: boolean;
  dadosAte: string | null;
  calculadoEm: string | null;
  stockToneladas: number;
  toneladasRisco: number;
  valorRiscoKz: number;
  problema: string | null;
}

export interface PainelGateway {
  id: string;
  nome: string;
  estado: EstadoLigacao;
  ultimoContactoEm: string | null;
  leiturasPendentes: number;
}

export interface PainelUnidade {
  id: string;
  nome: string;
  localidade: string;
  cliente: string;
  piorEstado: EstadoSilo;
  alertasAbertos: number;
  gateways: PainelGateway[];
  silos: PainelSilo[];
  stockToneladas: number;
  toneladasRisco: number;
  valorRiscoKz: number;
}

export interface Painel {
  geradoEm: string;
  alertasAbertos: number;
  alertasCriticos: number;
  unidades: PainelUnidade[];
  toneladasRisco: number;
  valorRiscoKz: number;
}

// ---------- Mapa de calor (RF-29) ----------

export interface Limites {
  temperaturaAtencao: number;
  temperaturaCritica: number;
  velocidadeAtencao: number;
  velocidadeCritica: number;
  faixaMinima: number;
  faixaMaxima: number;
  janelaAnaliseHoras: number;
}

export interface SensorMapa {
  id: string;
  endereco: string;
  nivel: number;
  alturaMetros: number;
  estado: EstadoSensor;
  temperatura: number | null;
  velocidadeGrausDia: number | null;
  diasAteCritico: number | null;
  ultimaLeituraEm: string | null;
  motivo: string | null;
}

export interface CaboMapa {
  numero: number;
  posicaoX: number;
  posicaoY: number;
  sensores: SensorMapa[];
}

export interface MapaSilo {
  siloId: string;
  codigo: string;
  unidadeId: string;
  unidade: string;
  tipoGrao: string;
  alturaMetros: number;
  numeroCabos: number;
  numeroNiveis: number;
  limites: Limites;
  estado: EstadoSilo;
  indiceRisco: number;
  diasAteCritico: number | null;
  semComunicacao: boolean;
  calculadoEm: string | null;
  dadosAte: string | null;
  cabos: CaboMapa[];
  capacidadeToneladas: number;
  stockToneladas: number;
  toneladasRisco: number;
  valorRiscoKz: number;
  problema: string | null;
}

// ---------- Gráfico (RF-30) ----------

export interface PontoHora {
  hora: string;
  media: number;
  minimo: number;
  maximo: number;
  leituras: number;
}

export interface PontoPrevisao {
  dataHora: string;
  temperatura: number;
}

export interface GraficoSensor {
  sensorId: string;
  endereco: string;
  siloId: string;
  silo: string;
  cabo: number;
  nivel: number;
  alturaMetros: number;
  limites: Limites;
  estado: EstadoSensor;
  temperatura: number | null;
  velocidadeGrausDia: number | null;
  diasAteCritico: number | null;
  criticoPrevistoEm: string | null;
  motivo: string | null;
  desde: string;
  ate: string;
  historico: PontoHora[];
  previsao: PontoPrevisao[];
}

// ---------- Alertas (RF-18 a RF-20) ----------

export interface Alerta {
  id: string;
  siloId: string;
  silo: string;
  unidade: string;
  sensorId: string;
  sensor: string;
  regra: string;
  titulo: string;
  categoria: Categoria;
  severidade: Severidade;
  estado: EstadoAlerta;
  mensagem: string;
  temperatura: number | null;
  velocidadeGrausDia: number | null;
  diasAteCritico: number | null;
  mediaVizinhos: number | null;
  criadoEm: string;
  actualizadoEm: string;
  reconhecidoPor: string | null;
  reconhecidoEm: string | null;
  tratamentoPor: string | null;
  tratamentoEm: string | null;
  resolvidoPor: string | null;
  resolvidoEm: string | null;
  accao: TipoAccao | null;
  accaoDescricao: string | null;
  condicaoNormalDesde: string | null;
  /** Semana 6 (RN-11): desde quando é Crítico e até onde já foi escalado. */
  criticoDesde: string | null;
  nivelEscalonamento: "Nenhum" | "Gestor" | "Director";
  escaladoEm: string | null;
}

export interface Notificacao {
  canal: string;
  destino: string;
  assunto: string;
  estado: "Enviada" | "Simulada" | "Falhou";
  erro: string | null;
  enviadaEm: string;
}

export interface AlertaDetalhe {
  alerta: Alerta;
  notificacoes: Notificacao[];
}

/** Evento recebido por Server-Sent Events (GET /api/eventos). */
export interface EventoSiloWatch {
  tipo: "analise" | "alerta";
  unidadeId: string;
  siloId: string;
  alertaId: string | null;
  severidade: string | null;
  em: string;
}

// ---------- Semana 5: lotes, meteorologia, arejamento e escoamento ----------

export interface Movimento {
  dataHora: string;
  toneladas: number;
  destino: string;
}

export interface Lote {
  id: string;
  dataEntrada: string;
  toneladasEntrada: number;
  toneladasActuais: number;
  humidadeEntrada: number;
  impurezas: number;
  origem: string | null;
  precoToneladaKz: number;
  estado: "Activo" | "Esgotado";
  movimentos: Movimento[];
}

export interface StockSilo {
  siloId: string;
  codigo: string;
  capacidadeToneladas: number;
  stockToneladas: number;
  capacidadeLivreToneladas: number;
  precoMedioToneladaKz: number;
  valorStockKz: number;
  humidadeEntradaMedia: number | null;
  dataEntradaMaisAntiga: string | null;
  lotes: Lote[];
}

export interface HoraMeteo {
  hora: string;
  temperatura: number;
  humidadeRelativa: number;
  precipitacaoMm: number;
  probabilidadeChuva: number | null;
  chuva: boolean;
}

export interface JanelaArejamento {
  inicio: string;
  fim: string;
  horas: number;
  energiaKWh: number;
  temperaturaExteriorMedia: number;
  humidadeMedia: number;
  diferencaMedia: number;
}

export interface DecisaoArejamento {
  id: string;
  inicio: string;
  fim: string;
  energiaKWh: number;
  estado: "Aceite" | "Rejeitada" | "Executada";
  registadaPor: string;
  registadaEm: string;
  executadaPor: string | null;
  executadaEm: string | null;
  nota: string | null;
}

export interface ArejamentoSilo {
  siloId: string;
  codigo: string;
  estado: EstadoSilo;
  indiceRisco: number;
  potenciaKw: number;
  temperaturaGrao: number | null;
  deltaTMinimo: number;
  humidadeMaxima: number;
  janelas: JanelaArejamento[];
  recomendada: JanelaArejamento | null;
  explicacao: string;
  horasFavoraveis: string[];
  decisoes: DecisaoArejamento[];
}

export interface ArejamentoUnidade {
  unidadeId: string;
  unidade: string;
  fonte: string;
  obtidaEm: string | null;
  emCache: boolean;
  agora: HoraMeteo | null;
  previsao: HoraMeteo[];
  silos: ArejamentoSilo[];
}

export interface PosicaoEscoamento {
  posicao: number;
  siloId: string;
  codigo: string;
  unidadeId: string;
  unidade: string;
  stockToneladas: number;
  estado: EstadoSilo;
  indiceRisco: number;
  diasAteCritico: number | null;
  humidadeEntrada: number | null;
  dataEntrada: string | null;
  toneladasRisco: number;
  valorRiscoKz: number;
  criterio: "Risco" | "DiasAteCritico" | "Humidade" | "DataEntrada";
  justificacao: string;
}

// ---------- Semana 6: auditoria (RF-36) ----------

export interface RegistoAuditoria {
  id: string;
  dataHora: string;
  utilizador: string;
  perfil: string | null;
  entidade: string;
  alvo: string;
  accao: "Criado" | "Alterado" | "Removido";
  campo: string | null;
  valorAnterior: string | null;
  valorNovo: string | null;
  siloId: string | null;
}
