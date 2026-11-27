export type Confidence = 'None' | 'Low' | 'Medium' | 'High'
export type SourceUse = 'Selected' | 'Agrees' | 'Conflicts' | 'Excluded' | 'Partial' | 'Missing'

export interface SourceTotal { source: string; valueMw: number | null; plantsReporting: number; plantsExpected: number; note: string }
export interface SourceReading { source: string; valueMw: number | null; coverage: number; use: SourceUse; refs: string[]; note: string | null }

export interface FleetHour {
  hour: string; valueMw: number | null; targetMw: number | null; deviationMw: number | null
  confidence: Confidence; rangeMin: number | null; rangeMax: number | null; bySource: SourceTotal[]; notes: string[]
}

export interface PlantHour {
  plant: string; hour: string; valueMw: number | null; confidence: Confidence; basis: string
  sources: SourceReading[]; targetMw: number | null; deviationMw: number | null; notes: string[]
}

export interface EnergyTotal {
  scope: string; energyMwh: number | null; planMwh: number | null; deviationMwh: number | null
  confidence: Confidence; rangeMin: number | null; rangeMax: number | null; hoursIncluded: number; hoursExpected: number; notes: string[]
}

export interface DataIssue {
  code: string; severity: 'Info' | 'Warning' | 'Critical'; source: string; plant: string | null
  from: string | null; to: string | null; description: string; recordRefs: string[]; handling: string
}

export interface Stoppage {
  plant: string; from: string; to: string; kind: 'PlannedStop' | 'UnplannedStop' | 'DataGapNotStop'
  confidence: Confidence; measured: string; explanation: string; unknown: string; refs: string[]
}

export interface EventAssessment {
  eventId: string; plant: string; time: string; text: string; category: string
  expectation: string; observation: string
  verdict: 'Corroborated' | 'NotCorroborated' | 'Contradicted' | 'NotTestable' | 'UntrustedInstruction'
  evidence: string[]
}

export interface ReviewCandidate {
  plant: string; rank: number; priority: string; category: string; score: number; shortfallMwh: number
  scoreBreakdown: string[]; measured: string[]; possibleExplanations: string[]; unknowns: string[]; evidence: string[]
}

export interface Dashboard {
  asOf: string; window: { from: string; to: string }
  total: EnergyTotal; plantTotals: EnergyTotal[]
  fleetHours: FleetHour[]; plantHours: PlantHour[]; issues: DataIssue[]; stoppages: Stoppage[]
  events: EventAssessment[]; unexplained: { plant: string; code: string; description: string }[]; reviews: ReviewCandidate[]
}

export interface AgentMode { mode: 'deterministic' | 'claude'; label: string; reason: string; lastLlmError: string | null }

export interface PackageFile { source: string; fileName: string; originalName: string; rows: number; sha256: string }
export interface DataPackageInfo {
  id: string; name: string; path: string; origin: string; createdAt: string; files: PackageFile[]; warnings: string[]
}
export interface ImportResult { ok: boolean; package: DataPackageInfo | null; errors: string[]; warnings: string[]; ignored: string[] }

export interface Meta {
  dataPath: string; asOf: string; reportingOffset: string; llmMode: string
  agentMode: AgentMode
  package: { id: string; name: string; asOfOverride: string | null }
  plants: { id: string; bCode: string; capacityMw: number }[]
  files: { source: string; fileName: string; present: boolean; rowCount: number; sha256: string | null }[]
}

export interface Fact {
  label: string; value: number | null; unit: string; sources: string; coverage: string
  confidence: Confidence; refs: string[]; note?: string | null
}

export interface Draft {
  draftId: string; plant: string; priority: string; category: string; title: string
  measured: string[]; possibleExplanations: string[]; unknowns: string[]; evidence: string[]; scoreBreakdown: string[]
  idempotencyKey: string; contentHash: string; dataAsOf: string; status: 'Draft' | 'Submitted'
  submittedCaseId?: string | null; approvedBy?: string | null; submittedAt?: string | null
}

export interface AgentAnswer {
  sessionId: string; turn: number; mode: string; text: string
  facts: Fact[]; explanations: string[]; unknowns: string[]; drafts: Draft[]
  clarification: { question: string; options: string[] } | null
  toolCalls: { tool: string; args: Record<string, string>; summary: string; isError: boolean; durationMs: number }[]
  warnings: string[]
}

export interface TraceEvent {
  sessionId: string; turn: number; seq: number; at: string; type: string
  tool?: string; args?: unknown; summary?: string; durationMs?: number; error?: string; next?: string
}

export interface SubmitResult { outcome: string; message: string; draft: Draft | null; caseId: string | null }

export interface SourceScore {
  source: string; plantHours: number; agreed: number; conflicted: number; excluded: number; partialOrMissing: number
  agreementRate: number; issueCodes: string[]; worstPlants: string[]; verdict: string
}
export interface PlantRank {
  plant: string; energyMwh: number | null; planMwh: number | null; deviationMwh: number | null; deviationPct: number | null
  criticalIssues: number; warningIssues: number; confidence: Confidence
}
export interface Insights { sources: SourceScore[]; ranking: PlantRank[] }
