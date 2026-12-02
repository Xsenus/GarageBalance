import { AnnualAccrualHoldNotice } from './AnnualAccrualHoldNotice'
import { Fragment, lazy, Suspense, useCallback, useEffect, useEffectEvent, useId, useMemo, useRef, useState } from 'react'
import type { CSSProperties, FormEvent, KeyboardEvent, MouseEvent, PointerEvent as ReactPointerEvent, ReactNode } from 'react'
import { ChevronDown, ChevronRight, CircleAlert, CircleHelp, Database, FileText, Gavel, History, LoaderCircle, Pencil, RotateCcw, Save, Search, Trash2, UserRound, WalletCards, Warehouse, X } from 'lucide-react'
import type { AuthResponse } from '../../services/authApi'
import type { AccountingTypeDto, DictionaryClient, GarageDto, IrregularPaymentDto, StaffMemberDto, SupplierDto, SupplierGroupDto, TariffDto } from '../../services/dictionariesApi'
import type { AccrualDto, CreateAccrualRequest, CreateExpenseOperationRequest, CreateIncomeOperationRequest, CreateMeterReadingRequest, CreateSupplierAccrualRequest, ExpensePaymentSource, ExpensePaymentType, ExpenseWorksheetDto, ExpenseWorksheetStaffBreakdownDto, ExpenseWorksheetSupplierBreakdownDto, ExpenseWorksheetSupplierBreakdownEntryDto, FinanceClient, FinancePagedResult, FinanceSummaryDto, FinancialJournalEntryDto, FinancialOperationDto, GarageFullPaymentQuoteDto, GarageOverdueDebtDto, GenerateSupplierGroupSalaryAccrualsRequest, MeterReadingDto, MissingMeterReadingDto, RegularAccrualRecalculationPreviewDto, StaffSalaryAdjustmentDto, StaffSalaryAdjustmentType, SupplierAccrualDto } from '../../services/financeApi'
import { FinanceApiError } from '../../services/financeApi'
import type { FundsClient } from '../../services/fundsApi'
import { fundsApi } from '../../services/fundsApi'
import type { IntegrationClient } from '../../services/integrationsApi'
import { normalizeAccrualReasonDisplayMode } from '../../services/settingsApi'
import type { AccrualReasonDisplayMode, ApplicationSettingsClient } from '../../services/settingsApi'
import { hasPermission, permissions } from '../../shared/accessControl'
import { AsyncErrorState, BackgroundRefreshStatus, EmptyState, LoadingSkeleton, StatusMessage, TableLoadingState } from '../../shared/AsyncState'
import { scheduleDebouncedRequest, scheduleDelayedAction } from '../../shared/debouncedRequest'
import type { FinanceEditorKey, FinanceSectionKey } from '../../shared/financeWorkbench'
import { financeSectionOptions, formatFinanceGarageLabel, formatFinanceIncomeGarageSearchStatus, formatFinanceVisibleListStatus, getFinanceContextMenuLabel, getFinanceEditorFieldLabel, getFinanceEditorSavingScope, getFinanceEditorSubmitLabel, getFinanceEditorTitle, getFinanceEditorUiLabel, getFinanceEditorValidationTitle, getFinanceFallbackLabel, getFinanceMeterKindLabel, getFinanceOptionalText, getFinancePanelLabel, getFinanceSectionDescription, getFinanceTableHeaders, getFinanceToolbarLabel, getFinanceVisibleListEmptyLabel, getFinanceVisibleListTableHeaders, getFinanceVisibleListTableLabel } from '../../shared/financeWorkbench'
import type { ChangePreview } from '../../shared/changePreview'
import { appendChangePreview, formatChangeDate, formatChangeMoney, formatChangeText } from '../../shared/changePreview'
import { ChangePreviewList } from '../../shared/ChangePreviewList'
import { ForegroundDialogError, FormError, FormValidationSummary } from '../../shared/formFeedback'
import { FormField } from '../../shared/FormField'
import { formatAccrualSource, formatCount, formatDateOnly, formatDebtAmount, formatDebtLabel, formatMissingMeterReadings, formatMoney, formatMonth, formatOperationTime, formatPaymentAllocations, getDebtClassName, getCurrentMonthInputValue, getLocalDateInputValue, getPreviousMonthInputValue } from '../../shared/formatters'
import { fitContextMenuToViewport, focusAfterDomUpdate, handleMenuArrowNavigation, restoreFocusAfterClose, useCloseOnOutsidePointer, useDismissOnWindowClick, useEscapeKey, useFocusOnOpen, useFocusTrap, useRestoreFocusOnClose } from '../../shared/focusHooks'
import { LocalizedDatePicker } from '../../shared/LocalizedDatePicker'
import { MoneyInput, MoneyTextInput } from '../../shared/MoneyInput'
import { NegativeFundBalanceConfirmation } from './NegativeFundBalanceConfirmation'
import { GarageAccrualActions } from './GarageAccrualActions'
import type { GarageAccrualActionTarget } from './GarageAccrualActions'
import { useExpenseFundOptions } from './useExpenseFundOptions'
import { MeterReadingInput } from '../../shared/MeterReadingInput'
import { SelectControl } from '../../shared/SelectControl'
import { ReportPeriodQuickSelect } from '../../shared/ReportPeriodQuickSelect'
import { TablePagination } from '../../shared/TablePagination'
import { useColumnResize } from '../../shared/useColumnResize'
import { getAccrualValidationErrors, getExpenseValidationErrors, getIncomeValidationErrors, getMeterReadingValidationErrors, getSupplierAccrualValidationErrors, getSupplierGroupSalaryValidationErrors } from '../../shared/validation'
import { formatPaymentMoney, parsePaymentMoney } from './paymentMoneyFormatting'
import { formatFinanceGarageReference, formatFinanceReference } from './financeChangePreview'
import { calculateCashAndBankTotal, calculateExpenseWorksheetClosingBalance, toSignedExpenseWorksheetBalance } from './expenseWorksheetBalances'
import { expensePaymentTypeOptions, formatExpensePaymentSource, formatExpensePaymentType } from './expensePaymentTypes'
import { rankGarageSearchResults } from './garageSearchRanking'
import { getGarageBalancePresentation, toSignedGarageNetBalance, toSignedGarageSplitBalance } from './garageBalancePresentation'
import { createGarageIncomeRowsFromWorksheet, formatPaymentPrototypeMonthLabel, getAccrualCalculationSummary, getGarageIncomeCalculationIssue, getGarageIncomeRowTitle, isFeePaymentClosed, mergeSavedGarageAccrual, normalizeGarageDebtAfterForHistory, shouldShowAccrualReason } from './garageIncomeWorksheetRows'
import { preserveWorksheetCalculationDiagnostics } from './worksheetRefreshDiagnostics'
import type { GarageIncomePrototypeRow } from './garageIncomeWorksheetRows'
import { createFullPaymentAllocations, getFullPaymentRows, roundPaymentMoney, sumPaymentDebt, toMoneyMinorUnits } from './fullPaymentPlan'
import { getFirstLinkedSupplier, getSupplierAccrualExpenseType } from './supplierAccrualLink'
import { selectedGaragePreference, shouldRestoreSelectedGarageAfterReload } from './financeDisplayPreferences'
import { useActionCommentSettings } from '../../shared/ActionCommentSettings'
import type { AuditPanelPreset, PaymentOpenTarget, WorkspaceOpenContext, WorkspaceSection } from '../../shared/workspaceNavigation'
import { loadStoredWorkspaceView, saveStoredWorkspaceView, workspaceViewStorageKeys } from '../../shared/workspaceViewState'
import { isInteractiveTableRowTarget } from '../../shared/tableRowInteraction'

const FinancialJournalPanel = lazy(() => import('./FinancialJournalPanel').then((module) => ({ default: module.FinancialJournalPanel })))
const ExpenseBatchPaymentDialog = lazy(() => import('./ExpenseBatchPaymentDialog'))
const advancedFinanceToolsVisible = false
const garageRefreshError = 'Изменения сохранены, но не удалось обновить баланс и просроченную задолженность. Обновите страницу.'

const regularAccrualRecalculationActionLabels: Record<RegularAccrualRecalculationPreviewDto['rows'][number]['action'], string> = {
  update: 'Изменить сумму и снимок',
  cancel: 'Отменить неоплаченное начисление',
  snapshot: 'Обновить расчётный снимок',
  unchanged: 'Без изменений',
  paid: 'Оплачено — защищено',
  error: 'Требует исправления',
}

type AccrualBreakdown =
  | { kind: 'garage'; accrual: AccrualDto }
  | { kind: 'supplier'; accrual: SupplierAccrualDto }

const financeScreenRequestLimit = 50
const financePreviewRequestLimit = 8
const dictionaryScreenRequestLimit = 100
const garageSearchTimeoutMs = 10_000
type ExpenseWorksheetColumnKey = 'recipient' | 'service' | 'opening' | 'cost' | 'paid' | 'closing' | 'fund' | 'action'
type ExpenseWorksheetColumnDefinition = { key: ExpenseWorksheetColumnKey; label: string; defaultWidth: number; minWidth: number }
type IncomeWorksheetColumnKey = 'month' | 'service' | 'meter' | 'difference' | 'accrued' | 'payment' | 'paid' | 'balance'
type IncomeWorksheetColumnDefinition = { key: IncomeWorksheetColumnKey; label: string; defaultWidth: number; minWidth: number }
const incomeWorksheetColumnStorageKey = 'garagebalance.payments.incomeWorksheetColumnWidths'
const incomeWorksheetColumnDefinitions: IncomeWorksheetColumnDefinition[] = [
  { key: 'month', label: 'Месяц', defaultWidth: 90, minWidth: 72 },
  { key: 'service', label: 'Услуга', defaultWidth: 320, minWidth: 180 },
  { key: 'meter', label: 'Счётчик', defaultWidth: 132, minWidth: 108 },
  { key: 'difference', label: 'Разница', defaultWidth: 92, minWidth: 76 },
  { key: 'accrued', label: 'Начислено', defaultWidth: 132, minWidth: 104 },
  { key: 'payment', label: 'Платёж', defaultWidth: 144, minWidth: 120 },
  { key: 'paid', label: 'Оплачено', defaultWidth: 116, minWidth: 92 },
  { key: 'balance', label: 'Баланс', defaultWidth: 124, minWidth: 100 },
]
const expenseWorksheetColumnStorageKey = 'garagebalance.payments.expenseWorksheetColumnWidths'
const expenseWorksheetColumnDefinitions: ExpenseWorksheetColumnDefinition[] = [
  { key: 'recipient', label: 'Получатель', defaultWidth: 190, minWidth: 130 },
  { key: 'service', label: 'Услуга', defaultWidth: 180, minWidth: 120 },
  { key: 'opening', label: 'Входящий баланс', defaultWidth: 135, minWidth: 96 },
  { key: 'cost', label: 'Стоимость', defaultWidth: 115, minWidth: 88 },
  { key: 'paid', label: 'Оплачено', defaultWidth: 110, minWidth: 82 },
  { key: 'closing', label: 'Исходящий баланс', defaultWidth: 135, minWidth: 96 },
  { key: 'fund', label: 'Текущий размер фонда', defaultWidth: 150, minWidth: 112 },
  { key: 'action', label: 'Действие', defaultWidth: 86, minWidth: 72 },
]

function getDefaultIncomeWorksheetColumnWidths() {
  return incomeWorksheetColumnDefinitions.reduce<Record<IncomeWorksheetColumnKey, number>>((widths, column) => {
    widths[column.key] = column.defaultWidth
    return widths
  }, {} as Record<IncomeWorksheetColumnKey, number>)
}

function loadIncomeWorksheetColumnWidths() {
  const defaults = getDefaultIncomeWorksheetColumnWidths()
  try {
    const value = window.localStorage.getItem(incomeWorksheetColumnStorageKey)
    if (!value) return defaults
    const stored = JSON.parse(value) as Partial<Record<IncomeWorksheetColumnKey, number>>
    return incomeWorksheetColumnDefinitions.reduce<Record<IncomeWorksheetColumnKey, number>>((widths, column) => {
      const width = stored[column.key]
      widths[column.key] = typeof width === 'number' && Number.isFinite(width) ? Math.max(column.minWidth, width) : defaults[column.key]
      return widths
    }, {} as Record<IncomeWorksheetColumnKey, number>)
  } catch {
    return defaults
  }
}

function saveIncomeWorksheetColumnWidths(widths: Record<IncomeWorksheetColumnKey, number>) {
  try {
    window.localStorage.setItem(incomeWorksheetColumnStorageKey, JSON.stringify(widths))
  } catch {
    // Column widths are an optional local UI preference.
  }
}

function getDefaultExpenseWorksheetColumnWidths() {
  return expenseWorksheetColumnDefinitions.reduce<Record<ExpenseWorksheetColumnKey, number>>((widths, column) => {
    widths[column.key] = column.defaultWidth
    return widths
  }, {} as Record<ExpenseWorksheetColumnKey, number>)
}

function loadExpenseWorksheetColumnWidths() {
  const defaults = getDefaultExpenseWorksheetColumnWidths()
  try {
    const value = window.localStorage.getItem(expenseWorksheetColumnStorageKey)
    if (!value) return defaults
    const stored = JSON.parse(value) as Partial<Record<ExpenseWorksheetColumnKey, number>>
    return expenseWorksheetColumnDefinitions.reduce<Record<ExpenseWorksheetColumnKey, number>>((widths, column) => {
      const width = stored[column.key]
      widths[column.key] = typeof width === 'number' && Number.isFinite(width) ? Math.max(column.minWidth, width) : defaults[column.key]
      return widths
    }, {} as Record<ExpenseWorksheetColumnKey, number>)
  } catch {
    return defaults
  }
}

function saveExpenseWorksheetColumnWidths(widths: Record<ExpenseWorksheetColumnKey, number>) {
  try {
    window.localStorage.setItem(expenseWorksheetColumnStorageKey, JSON.stringify(widths))
  } catch {
    // Column widths are an optional local UI preference.
  }
}
type FinanceRecord = FinancialOperationDto | AccrualDto | SupplierAccrualDto | MeterReadingDto
type FinancePreviewStatuses = {
  operations: boolean
  accruals: boolean
  supplierAccruals: boolean
  meterReadings: boolean
}

class LatestRequestSequence {
  private currentRequestId = 0

  begin() {
    this.currentRequestId += 1
    return this.currentRequestId
  }

  invalidate() {
    this.currentRequestId += 1
  }

  isLatest(requestId: number) {
    return requestId === this.currentRequestId
  }
}
type CancelFinanceTarget = {
  section: FinanceSectionKey
  record: FinanceRecord
  reason: string
}
type RestoreFinanceTarget = {
  section: FinanceSectionKey
  record: FinanceRecord
}
type PaymentsPrototypeDialogKey = 'bank'

type PaymentPrototypeRow = {
  rowKind?: 'supplier' | 'staff' | string
  supplierId?: string | null
  staffMemberId?: string | null
  expenseTypeId?: string | null
  expenseFundName?: string | null
  item: string
  counterparty?: string
  openingDebt: number
  openingAdvance: number
  closingDebt: number
  closingAdvance: number
  cost: number | string
  baseAccrual?: number
  bonus?: number
  penalty?: number
  paid: number | string
  balance: number | string
  collected: number | string
  difference: number | string
  action: boolean
  operationId?: string | null
  operationDate?: string | null
  accountingMonth?: string | null
  expensePaymentType?: ExpensePaymentType | null
  expensePaymentSource?: ExpensePaymentSource | null
  documentNumber?: string | null
  comment?: string | null
  operationVersion?: string | null
}

type PayoutEditRecord = {
  id: string
  supplierId?: string | null
  staffMemberId?: string | null
  expenseTypeId: string
  expensePaymentType?: ExpensePaymentType | null
  expensePaymentSource: ExpensePaymentSource
  expenseFundId?: string | null
  counterpartyName?: string | null
  operationDate: string
  accountingMonth: string
  amount: number
  documentNumber?: string | null
  comment?: string | null
  version: string
}

type PayoutContextMenuState = {
  row: PaymentPrototypeRow
  item?: ExpenseWorksheetSupplierBreakdownEntryDto
  x: number
  y: number
}

type PayoutCancelState = {
  id: string
  version: string
  label: string
  accountingMonth: string
  reason: string
  error: string | null
}

type ExpenseSupplierBreakdownState = {
  loading: boolean
  value: ExpenseWorksheetSupplierBreakdownDto | ExpenseWorksheetStaffBreakdownDto | null
  error: string | null
}

type PaymentsPrototypeGarage = {
  id: string
  number: string
  ownerName: string
  phone: string
  peopleCount: number
  floorCount: number
  balance: number
  overdueDebt: number
}

type GarageIncomeWorksheetPeriodSummary = {
  heldAnnualYears: number[]
  openingBalance: number
  openingDebt: number
  unrepresentedOpeningDebt: number
  accrualTotal: number
  incomeTotal: number
  advanceTotal: number
  closingBalance: number
  closingDebt: number
}

type GaragePaymentHistoryPrototypeRow = {
  id: string
  date: string
  time: string
  serviceAccrualTotal: number | null
  amount: number
  purpose: string
  serviceDebtAfter: number | null
  debtAfter: number
  operation?: FinancialOperationDto
}

type GaragePaymentHistoryEditState = {
  row: GaragePaymentHistoryPrototypeRow
  amount: string
  operationDate: string
  accountingMonth: string
  documentNumber: string
  comment: string
  error: string | null
}

type GaragePaymentHistoryCancelState = {
  row: GaragePaymentHistoryPrototypeRow
  reason: string
  error: string | null
  negativeFundBalanceRequired: boolean
  negativeFundBalanceConfirmed: boolean
}

type EarlyElectricityPaymentConfirmationState = {
  row: GarageIncomePrototypeRow
  previousPaymentDate: string
  daysSincePreviousPayment: number
}

type HistoricalMeterReadingSaveState = {
  row: GarageIncomePrototypeRow
  reason: string
  error: string | null
}

type GaragePaymentIncomeType = {
  id: string
  code: string | null
}

type FullPaymentPrototypePeriodOption = {
  value: string
  label: string
  debt: number
  lines: FullPaymentPrototypePlanLine[]
}

type FullPaymentPrototypePlanLine = {
  key: string
  label: string
  periodLabel: string
  amount: number
}

type FullPaymentPrototypeSubmitRequest = {
  period: string
  amount: number
  comment: string
}

type GarageAccrualPrototypeSubmitRequest = {
  basis: string
  amount: number
  accountingMonth: string
  comment: string
}

type PenaltyAccrualPrototypeSubmitRequest = {
  accountingMonth: string
  amount: number
  reason: string
}

type ExpensePrototypeDialogPreset = {
  expensePaymentSource: ExpensePaymentSource
  expenseTypeName?: string
  supplierId?: string
  accountingMonth?: string
  amount?: number
  rowIndex?: number
  record?: PayoutEditRecord
}

type StaffPaymentPrototypeDialogPreset = {
  staffMemberName?: string
  staffMemberId?: string
  accountingMonth?: string
  amount?: number
  rowIndex?: number
  record?: PayoutEditRecord
}

type StaffSalaryAdjustmentPrototypeDialogPreset = {
  adjustmentType: StaffSalaryAdjustmentType
  accountingMonth: string
  record?: StaffSalaryAdjustmentDto
}

type StaffSalaryAdjustmentCancelState = {
  adjustment: StaffSalaryAdjustmentDto
  accountingMonth: string
  reason: string
  error: string | null
}

type ExpensePrototypeSubmitRequest = {
  supplierId?: string
  counterpartyName: string
  expenseTypeId: string
  expensePaymentType: ExpensePaymentType
  expensePaymentSource: ExpensePaymentSource
  expenseFundId?: string
  confirmNegativeFundBalance: boolean
  operationDate: string
  accountingMonth: string
  amount: number
  documentNumber: string
  comment: string
  rowIndex?: number
}

type StaffPaymentPrototypeSubmitRequest = {
  expensePaymentSource: ExpensePaymentSource
  staffMemberId: string
  operationDate: string
  accountingMonth: string
  amount: number
  documentNumber: string
  comment: string
  rowIndex?: number
}

type StaffSalaryAdjustmentPrototypeSubmitRequest = {
  staffMemberId: string
  accountingMonth: string
  adjustmentType: StaffSalaryAdjustmentType
  amount: number
  documentNumber: string
  reason: string
}

type SupplierAccrualPrototypeSubmitRequest = {
  supplierId: string
  expenseTypeId: string
  accountingMonth: string
  amount: number
  source: 'manual' | 'regular'
  documentNumber: string
  comment: string
}

type SupplierAccrualPrototypeDialogPreset = {
  item?: ExpenseWorksheetSupplierBreakdownEntryDto
  row?: PaymentPrototypeRow
}

function createExpenseRowsFromWorksheet(worksheet: ExpenseWorksheetDto): PaymentPrototypeRow[] {
  return worksheet.rows.map((row) => {
    const closingDebt = row.closingDebt ?? Math.max((row.openingBalance ?? 0) + row.accrualAmount - row.expenseAmount, 0)
    return {
      rowKind: row.rowKind,
      supplierId: row.supplierId,
      staffMemberId: row.staffMemberId,
      expenseTypeId: row.expenseTypeId,
      expenseFundName: row.expenseFundName,
      counterparty: row.counterpartyName ?? '',
      item: row.expenseTypeName,
      openingDebt: row.openingDebt ?? Math.max(row.openingBalance ?? 0, 0),
      openingAdvance: row.openingAdvance ?? Math.max(-(row.openingBalance ?? 0), 0),
      closingDebt,
      closingAdvance: row.closingAdvance ?? Math.max(-((row.openingBalance ?? 0) + row.accrualAmount - row.expenseAmount), 0),
      cost: row.accrualAmount,
      baseAccrual: row.baseAccrualAmount ?? row.accrualAmount,
      bonus: row.bonusAmount ?? 0,
      penalty: row.penaltyAmount ?? 0,
      paid: row.expenseAmount,
      balance: row.closingDebt ?? row.balance,
      collected: row.collectedAmount ?? '',
      difference: row.difference ?? '',
      action: row.rowKind !== 'episodic' && closingDebt > 0,
      operationId: row.operationId,
      operationDate: row.operationDate,
      accountingMonth: row.accountingMonth,
      expensePaymentType: row.expensePaymentType,
      expensePaymentSource: row.expensePaymentSource,
      documentNumber: row.documentNumber,
      comment: row.comment,
      operationVersion: row.operationVersion,
    }
  })
}

export function FinancePanel({
  auth,
  dictionaryClient,
  financeClient,
  fundsClient = fundsApi,
  settingsClient,
  initialTarget = null,
  onOpenAudit,
  onOpenWorkspaceSection,
}: {
  auth: AuthResponse
  dictionaryClient: DictionaryClient
  financeClient: FinanceClient
  fundsClient?: FundsClient
  integrationClient: IntegrationClient
  settingsClient: ApplicationSettingsClient
  initialTarget?: PaymentOpenTarget | null
  onOpenAudit?: (preset: AuditPanelPreset) => void
  onOpenWorkspaceSection?: (section: WorkspaceSection, context?: WorkspaceOpenContext | null) => void
}) {
  const [actionCommentsRequired] = useActionCommentSettings()
  const today = getLocalDateInputValue()
  const month = `${today.slice(0, 7)}-01`
  const [garages, setGarages] = useState<GarageDto[]>([])
  const [incomeGarageOptions, setIncomeGarageOptions] = useState<GarageDto[]>([])
  const [supplierGroups, setSupplierGroups] = useState<SupplierGroupDto[]>([])
  const [suppliers, setSuppliers] = useState<SupplierDto[]>([])
  const [staffMembers, setStaffMembers] = useState<StaffMemberDto[]>([])
  const [incomeTypes, setIncomeTypes] = useState<AccountingTypeDto[]>([])
  const [irregularPayments, setIrregularPayments] = useState<IrregularPaymentDto[]>([])
  const [expenseTypes, setExpenseTypes] = useState<AccountingTypeDto[]>([])
  const [operations, setOperations] = useState<FinancialOperationDto[]>([])
  const [accruals, setAccruals] = useState<AccrualDto[]>([])
  const [supplierAccruals, setSupplierAccruals] = useState<SupplierAccrualDto[]>([])
  const [meterReadings, setMeterReadings] = useState<MeterReadingDto[]>([])
  const [missingMeterReadings, setMissingMeterReadings] = useState<MissingMeterReadingDto[]>([])
  const [summary, setSummary] = useState<FinanceSummaryDto>({ incomeTotal: 0, expenseTotal: 0, accrualTotal: 0, balance: 0, debt: 0, operationCount: 0, accrualCount: 0, meterReadingCount: 0 })
  const [incomeForm, setIncomeForm] = useState({ garageId: '', incomeTypeId: '', operationDate: today, accountingMonth: month, amount: 0, documentNumber: '', comment: '' })
  const [expenseForm, setExpenseForm] = useState({
    supplierId: '',
    expenseTypeId: '',
    expensePaymentType: 'with_receipt' as ExpensePaymentType,
    expensePaymentSource: 'bank' as ExpensePaymentSource,
    expenseFundId: '',
    confirmNegativeFundBalance: false,
    operationDate: today,
    accountingMonth: month,
    amount: 0,
    documentNumber: '',
    comment: '',
  })
  const selectedExpenseSupplier = suppliers.find((supplier) => supplier.id === expenseForm.supplierId)
  const [accrualForm, setAccrualForm] = useState({ garageId: '', incomeTypeId: '', accountingMonth: month, amount: 0, source: 'manual' as 'manual' | 'regular', comment: '' })
  const [supplierAccrualForm, setSupplierAccrualForm] = useState({ supplierId: '', expenseTypeId: '', accountingMonth: month, amount: 0, source: 'manual' as 'manual' | 'regular', documentNumber: '', comment: '' })
  const supplierForAccrual = suppliers.find((supplier) => supplier.id === supplierAccrualForm.supplierId)
  const { serviceOptions: accrualServiceOptions, serviceLoadError: accrualServiceLoadError } = useSupplierExpenseServices(
    supplierForAccrual, expenseTypes, dictionaryClient.getSupplierServices, auth.accessToken,
  )
  const accrualService = accrualServiceOptions.find((service) => service.value === supplierAccrualForm.expenseTypeId)
  const { serviceOptions: expenseServiceOptions, serviceLoadError: expenseServiceLoadError } = useSupplierExpenseServices(
    selectedExpenseSupplier, expenseTypes, dictionaryClient.getSupplierServices, auth.accessToken,
  )
  const expenseService = expenseServiceOptions.find((service) => service.value === expenseForm.expenseTypeId)
  const [salaryForm, setSalaryForm] = useState({ supplierGroupId: '', accountingMonth: month, amount: 0, documentNumber: '', comment: '' })
  const [salaryStatus, setSalaryStatus] = useState<string | null>(null)
  const [meterForm, setMeterForm] = useState({ garageId: '', meterKind: 'water', accountingMonth: month, readingDate: today, currentValue: 0, comment: '' })
  const [incomeGarageSearch, setIncomeGarageSearch] = useState('')
  const [incomeGarageSearchStatus, setIncomeGarageSearchStatus] = useState<string | null>(null)
  const [activeFinanceSection, setActiveFinanceSection] = useState<FinanceSectionKey>(() => loadStoredWorkspaceView(
    workspaceViewStorageKeys.financeSection,
    financeSectionOptions.map((section) => section.key),
    'income',
  ))
  useEffect(() => {
    saveStoredWorkspaceView(workspaceViewStorageKeys.financeSection, activeFinanceSection)
  }, [activeFinanceSection])
  const [journalOpen, setJournalOpen] = useState(false)
  const [recalculationOpen, setRecalculationOpen] = useState(false)
  const [recalculationTariffs, setRecalculationTariffs] = useState<TariffDto[]>([])
  const [recalculationForm, setRecalculationForm] = useState({ incomeTypeId: '', tariffId: '', accountingMonth: month, reason: '' })
  const [recalculationPreview, setRecalculationPreview] = useState<RegularAccrualRecalculationPreviewDto | null>(null)
  const [recalculationError, setRecalculationError] = useState<string | null>(null)
  const [recalculationPending, setRecalculationPending] = useState(false)
  useRestoreFocusOnClose(recalculationOpen)
  const recalculationDialogRef = useFocusTrap<HTMLElement>(recalculationOpen)
  const recalculationCloseRef = useFocusOnOpen<HTMLButtonElement>(recalculationOpen && !recalculationPending)
  useEscapeKey(recalculationOpen && !recalculationPending, () => setRecalculationOpen(false))
  const [financeFilter, setFinanceFilter] = useState({ monthFrom: '', monthTo: '', search: '', includeCanceled: false })
  const financePeriodErrorId = useId()
  const financePeriodError = financeFilter.monthTo && financeFilter.monthFrom > financeFilter.monthTo
    ? 'Начало периода позже конца.' : ''
  const [financeSearchInput, setFinanceSearchInput] = useState('')
  const [financeEditor, setFinanceEditor] = useState<{ section: FinanceEditorKey; mode: 'create' | 'edit'; record?: FinanceRecord } | null>(null)
  const [financeEditorInitialSnapshot, setFinanceEditorInitialSnapshot] = useState('')
  const [pendingFinanceEditConfirmation, setPendingFinanceEditConfirmation] = useState<{
    kind: 'income' | 'expense' | 'accrual' | 'supplier-accrual'
    recordId: string
    objectName: string
    request: CreateIncomeOperationRequest | CreateExpenseOperationRequest | CreateAccrualRequest | CreateSupplierAccrualRequest
    changes: ChangePreview[]
  } | null>(null)
  const [financePage, setFinancePage] = useState<FinancePagedResult<FinanceRecord>>({ items: [], totalCount: 0, offset: 0, limit: 25 })
  const [financeSectionCounts, setFinanceSectionCounts] = useState<Record<FinanceSectionKey, number>>({ income: 0, expense: 0, accruals: 0, supplierAccruals: 0, meterReadings: 0 })
  const [financeContextMenu, setFinanceContextMenu] = useState<{ section: FinanceSectionKey; record?: FinanceRecord; x: number; y: number } | null>(null)
  const financeContextMenuTriggerRef = useRef<HTMLElement | null>(null)
  const financeEditorTriggerRef = useRef<HTMLElement | null>(null)
  const cancelFinanceTriggerRef = useRef<HTMLElement | null>(null)
  const restoreFinanceTriggerRef = useRef<HTMLElement | null>(null)
  const [financeWorkbenchRequests] = useState(() => new LatestRequestSequence())
  const financeWorkbenchControllerRef = useRef<AbortController | null>(null)
  const financeSummaryCacheRef = useRef<{ key: string; promise: Promise<FinanceSummaryDto> } | null>(null)
  const financeReferenceBundlePromiseRef = useRef<Promise<void> | null>(null)
  const financeReferenceBundleLoadedRef = useRef(false)
  const financeReferenceBundleGenerationRef = useRef(0)
  const financeReferencesControllerRef = useRef<AbortController | null>(null)
  const financeGarageReferencesPromiseRef = useRef<Promise<GarageDto[] | undefined> | null>(null)
  const financeGarageReferencesRef = useRef<GarageDto[] | null>(null)
  const [paymentsPrototypeDialog, setPaymentsPrototypeDialog] = useState<PaymentsPrototypeDialogKey | null>(null)
  const [paymentsPrototypeRefreshRevision, setPaymentsPrototypeRefreshRevision] = useState(0)
  const paymentsPrototypeTriggerRef = useRef<HTMLButtonElement | null>(null)
  const [financeEditorCloseConfirmation, setFinanceEditorCloseConfirmation] = useState(false)
  const [cancelFinanceTarget, setCancelFinanceTarget] = useState<CancelFinanceTarget | null>(null)
  const [restoreFinanceTarget, setRestoreFinanceTarget] = useState<RestoreFinanceTarget | null>(null)
  const [cancelFinanceReasonError, setCancelFinanceReasonError] = useState<string | null>(null)
  const [incomeValidationErrors, setIncomeValidationErrors] = useState<string[]>([])
  const [expenseValidationErrors, setExpenseValidationErrors] = useState<string[]>([])
  const [accrualValidationErrors, setAccrualValidationErrors] = useState<string[]>([])
  const [supplierAccrualValidationErrors, setSupplierAccrualValidationErrors] = useState<string[]>([])
  const [salaryValidationErrors, setSalaryValidationErrors] = useState<string[]>([])
  const [meterValidationErrors, setMeterValidationErrors] = useState<string[]>([])
  const [accrualBreakdown, setAccrualBreakdown] = useState<AccrualBreakdown | null>(null)
  const [financeReferenceLoading, setFinanceReferenceLoading] = useState(0)
  const [workbenchLoading, setWorkbenchLoading] = useState(false)
  const [workbenchLoaded, setWorkbenchLoaded] = useState(false)
  const [financePreviewLoading, setFinancePreviewLoading] = useState<FinancePreviewStatuses>({ operations: true, accruals: true, supplierAccruals: true, meterReadings: true })
  const [financePreviewFailures, setFinancePreviewFailures] = useState<FinancePreviewStatuses>({ operations: false, accruals: false, supplierAccruals: false, meterReadings: false })
  const [financePreviewReloadRevision, setFinancePreviewReloadRevision] = useState(0)
  const [paymentDisplaySettingsLoaded, setPaymentDisplaySettingsLoaded] = useState(false)
  const [showAllGarageOperations, setShowAllGarageOperations] = useState(false)
  const [showGarageDebtPeriodByDefault, setShowGarageDebtPeriodByDefault] = useState(true)
  const [accrualReasonDisplayMode, setAccrualReasonDisplayMode] = useState<AccrualReasonDisplayMode>('penalties_only')
  const [payoutEditEnabled, setPayoutEditEnabled] = useState(true)
  const [payoutDeleteEnabled, setPayoutDeleteEnabled] = useState(false)
  const [paymentDisplaySettingsError, setPaymentDisplaySettingsError] = useState<string | null>(null)
  const [saving, setSaving] = useState<string | null>(null)
  const salarySubmissionRef = useRef(false)
  const [error, setError] = useState<string | null>(null)
  const [financeReloadRevision, setFinanceReloadRevision] = useState(0)
  const referencesLoading = financeReferenceLoading !== 0
  const loading = workbenchLoading || !paymentDisplaySettingsLoaded || (showAllGarageOperations && !workbenchLoaded)
  const paymentsPrototypeLoading = referencesLoading
  const closeCancelFinanceDialog = useCallback(() => {
    setCancelFinanceTarget(null)
    setCancelFinanceReasonError(null)
    restoreFocusAfterClose(cancelFinanceTriggerRef)
  }, [setCancelFinanceReasonError, setCancelFinanceTarget])
  const closeRestoreFinanceDialog = useCallback(() => {
    setRestoreFinanceTarget(null)
    restoreFocusAfterClose(restoreFinanceTriggerRef)
  }, [])
  useRestoreFocusOnClose(Boolean(accrualBreakdown))
  useRestoreFocusOnClose(Boolean(financeEditor))
  useRestoreFocusOnClose(Boolean(financeContextMenu))
  useRestoreFocusOnClose(Boolean(pendingFinanceEditConfirmation))
  useRestoreFocusOnClose(Boolean(financeEditorCloseConfirmation))
  useRestoreFocusOnClose(Boolean(cancelFinanceTarget))
  useRestoreFocusOnClose(Boolean(restoreFinanceTarget))
  const accrualBreakdownCloseButtonRef = useFocusOnOpen<HTMLButtonElement>(Boolean(accrualBreakdown))
  const accrualBreakdownDialogRef = useFocusTrap<HTMLElement>(Boolean(accrualBreakdown))
  const financeEditorCloseButtonRef = useFocusOnOpen<HTMLButtonElement>(Boolean(financeEditor))
  const financeEditorDialogRef = useFocusTrap<HTMLElement>(Boolean(financeEditor))
  const financeEditConfirmationCancelRef = useFocusOnOpen<HTMLButtonElement>(Boolean(pendingFinanceEditConfirmation))
  const financeEditConfirmationDialogRef = useFocusTrap<HTMLElement>(Boolean(pendingFinanceEditConfirmation))
  const financeEditorCloseConfirmationCancelRef = useFocusOnOpen<HTMLButtonElement>(Boolean(financeEditorCloseConfirmation))
  const financeEditorCloseConfirmationDialogRef = useFocusTrap<HTMLElement>(Boolean(financeEditorCloseConfirmation))
  const cancelFinanceReasonRef = useFocusOnOpen<HTMLTextAreaElement>(Boolean(cancelFinanceTarget))
  const cancelFinanceDialogRef = useFocusTrap<HTMLElement>(Boolean(cancelFinanceTarget))
  const restoreFinanceCancelRef = useFocusOnOpen<HTMLButtonElement>(Boolean(restoreFinanceTarget))
  const restoreFinanceDialogRef = useFocusTrap<HTMLElement>(Boolean(restoreFinanceTarget))
  const financeContextMenuFirstItemRef = useFocusOnOpen<HTMLButtonElement>(Boolean(financeContextMenu))

  function getFinanceEditorFormSnapshot(section: FinanceEditorKey) {
    if (section === 'income') {
      return JSON.stringify(incomeForm)
    }
    if (section === 'expense') {
      return JSON.stringify(expenseForm)
    }
    if (section === 'accruals') {
      return JSON.stringify(accrualForm)
    }
    if (section === 'supplierGroupSalaryAccruals') {
      return JSON.stringify(salaryForm)
    }
    if (section === 'supplierAccruals') {
      return JSON.stringify(supplierAccrualForm)
    }
    return JSON.stringify(meterForm)
  }

  function hasUnsavedFinanceEditorChanges() {
    return Boolean(financeEditor && financeEditorInitialSnapshot && financeEditorInitialSnapshot !== getFinanceEditorFormSnapshot(financeEditor.section))
  }

  function closeFinanceEditor(options?: { skipConfirmation?: boolean }) {
    if (!financeEditor || salarySubmissionRef.current) {
      return
    }

    if (!options?.skipConfirmation && hasUnsavedFinanceEditorChanges()) {
      setFinanceEditorCloseConfirmation(true)
      return
    }

    setFinanceEditorCloseConfirmation(false)
    setPendingFinanceEditConfirmation(null)
    setFinanceEditorInitialSnapshot('')
    setFinanceEditor(null)
    restoreFocusAfterClose(financeEditorTriggerRef)
  }

  function confirmCloseFinanceEditor() {
    closeFinanceEditor({ skipConfirmation: true })
  }

  function openPaymentsPrototypeDialog(dialog: PaymentsPrototypeDialogKey, trigger?: HTMLButtonElement | null) {
    paymentsPrototypeTriggerRef.current = trigger ?? null
    setPaymentsPrototypeDialog(dialog)
  }

  function closePaymentsPrototypeDialog() {
    setPaymentsPrototypeDialog(null)
    restoreFocusAfterClose(paymentsPrototypeTriggerRef)
  }

  useEscapeKey(Boolean(accrualBreakdown), () => setAccrualBreakdown(null))
  useEscapeKey(Boolean(financeEditor) && !financeEditorCloseConfirmation && !pendingFinanceEditConfirmation, () => closeFinanceEditor())
  useEscapeKey(Boolean(pendingFinanceEditConfirmation), () => setPendingFinanceEditConfirmation(null))
  useEscapeKey(Boolean(financeEditorCloseConfirmation), () => setFinanceEditorCloseConfirmation(false))
  useEscapeKey(Boolean(cancelFinanceTarget) && !saving?.startsWith('cancel'), () => closeCancelFinanceDialog())
  useEscapeKey(Boolean(restoreFinanceTarget) && !saving?.startsWith('restore-finance'), () => closeRestoreFinanceDialog())
  useEscapeKey(Boolean(financeContextMenu), () => setFinanceContextMenu(null))
  useDismissOnWindowClick(Boolean(financeContextMenu), setFinanceContextMenu)
  const canWritePayments = hasPermission(auth, permissions.paymentsWrite)
  const visibleOperations = operations.slice(0, 8)
  const visibleAccruals = accruals.slice(0, 8)
  const visibleSupplierAccruals = supplierAccruals.slice(0, 8)
  const visibleMeterReadings = meterReadings.slice(0, 8)
  const operationPreviewTotal = summary.incomeCount !== undefined && summary.expenseCount !== undefined
    ? summary.incomeCount + summary.expenseCount
    : summary.operationCount
  const supplierAccrualPreviewTotal = summary.supplierAccrualCount ?? supplierAccruals.length
  const financePreviewPending = {
    operations: showAllGarageOperations && financePreviewLoading.operations,
    accruals: showAllGarageOperations && financePreviewLoading.accruals,
    supplierAccruals: showAllGarageOperations && financePreviewLoading.supplierAccruals,
    meterReadings: showAllGarageOperations && financePreviewLoading.meterReadings,
  }
  const financePreviewsError = Object.values(financePreviewFailures).some(Boolean)

  const ensureFinanceReferenceBundle = useCallback(async () => {
    if (financeReferenceBundleLoadedRef.current) {
      return true
    }

    if (!financeReferenceBundlePromiseRef.current) {
      const generation = financeReferenceBundleGenerationRef.current
      const controller = financeReferencesControllerRef.current!
      setFinanceReferenceLoading((value) => value | 1)
      setError(null)

      financeReferenceBundlePromiseRef.current = Promise.all([
        dictionaryClient.getSupplierGroups(auth.accessToken, undefined, dictionaryScreenRequestLimit, false, controller.signal),
        dictionaryClient.getSuppliers(auth.accessToken, undefined, undefined, dictionaryScreenRequestLimit, false, controller.signal),
        dictionaryClient.getStaffMembers(auth.accessToken, undefined, undefined, dictionaryScreenRequestLimit, false, controller.signal),
        dictionaryClient.getIncomeTypes(auth.accessToken, undefined, dictionaryScreenRequestLimit, false, controller.signal),
        dictionaryClient.getExpenseTypes(auth.accessToken, undefined, dictionaryScreenRequestLimit, false, controller.signal),
        dictionaryClient.getIrregularPayments(auth.accessToken, undefined, dictionaryScreenRequestLimit, false, controller.signal),
      ]).then(([loadedSupplierGroups, loadedSuppliers, loadedStaffMembers, loadedIncomeTypes, loadedExpenseTypes, loadedIrregularPayments]) => {
        if (controller.signal.aborted || generation !== financeReferenceBundleGenerationRef.current) {
          return
        }

        setSupplierGroups(loadedSupplierGroups)
        setSuppliers(loadedSuppliers)
        setStaffMembers(loadedStaffMembers)
        setIncomeTypes(loadedIncomeTypes)
        setExpenseTypes(loadedExpenseTypes)
        setIrregularPayments(loadedIrregularPayments)
        setIncomeForm((value) => ({ ...value, incomeTypeId: value.incomeTypeId || loadedIncomeTypes[0]?.id || '' }))
        setExpenseForm((value) => {
          const requestedSupplier = loadedSuppliers.find((supplier) => supplier.id === value.supplierId)
          const configuredSuppliers = loadedSuppliers.filter((supplier) => Boolean(
            getSupplierAccrualExpenseType(supplier, loadedExpenseTypes) && supplier.expenseFundId,
          ))
          const linkedSupplier = requestedSupplier && getSupplierAccrualExpenseType(requestedSupplier, loadedExpenseTypes) && requestedSupplier.expenseFundId
            ? requestedSupplier
            : getFirstLinkedSupplier(configuredSuppliers, loadedExpenseTypes)
          return {
            ...value,
            supplierId: linkedSupplier?.id ?? requestedSupplier?.id ?? loadedSuppliers[0]?.id ?? '',
            expenseTypeId: getSupplierAccrualExpenseType(linkedSupplier ?? requestedSupplier ?? loadedSuppliers[0], loadedExpenseTypes)?.id ?? '',
            expenseFundId: (linkedSupplier ?? requestedSupplier ?? loadedSuppliers[0])?.expenseFundId ?? '',
          }
        })
        setAccrualForm((value) => ({ ...value, incomeTypeId: value.incomeTypeId || loadedIncomeTypes[0]?.id || '' }))
        setSupplierAccrualForm((value) => {
          const requestedSupplier = loadedSuppliers.find((supplier) => supplier.id === value.supplierId)
          const linkedSupplier = requestedSupplier && getSupplierAccrualExpenseType(requestedSupplier, loadedExpenseTypes)
            ? requestedSupplier
            : getFirstLinkedSupplier(loadedSuppliers, loadedExpenseTypes)
          return {
            ...value,
            supplierId: linkedSupplier?.id ?? requestedSupplier?.id ?? loadedSuppliers[0]?.id ?? '',
            expenseTypeId: getSupplierAccrualExpenseType(linkedSupplier ?? requestedSupplier ?? loadedSuppliers[0], loadedExpenseTypes)?.id ?? '',
          }
        })
        setSalaryForm((value) => ({ ...value, supplierGroupId: value.supplierGroupId || loadedSupplierGroups[0]?.id || '' }))
        financeReferenceBundleLoadedRef.current = true
      })
    }

    const request = financeReferenceBundlePromiseRef.current
    const requestController = financeReferencesControllerRef.current
    try {
      await request
      return financeReferenceBundleLoadedRef.current
    } catch (caught) {
      if (!requestController?.signal.aborted && request === financeReferenceBundlePromiseRef.current) {
        setError(caught instanceof Error ? caught.message : 'Не удалось загрузить справочники для формы платежа.')
      }
      return false
    } finally {
      if (request === financeReferenceBundlePromiseRef.current) {
        financeReferenceBundlePromiseRef.current = null
        if (!requestController?.signal.aborted) {
          setFinanceReferenceLoading((value) => value & ~1)
        }
      }
    }
  }, [auth.accessToken, dictionaryClient])

  const ensureFinanceGarageReferences = useCallback(async () => {
    if (financeGarageReferencesRef.current) {
      return financeGarageReferencesRef.current
    }
    if (financeGarageReferencesPromiseRef.current) {
      return financeGarageReferencesPromiseRef.current
    }

    const controller = financeReferencesControllerRef.current!
    setFinanceReferenceLoading((value) => value | 2)
    setError(null)
    const request = (async () => {
      try {
        const loadedGarages = await dictionaryClient.getGarages(
          auth.accessToken,
          undefined,
          dictionaryScreenRequestLimit,
          false,
          controller.signal,
        )
        if (controller.signal.aborted) {
          return
        }

        setGarages(loadedGarages)
        setIncomeGarageOptions(loadedGarages)
        financeGarageReferencesRef.current = loadedGarages
        setIncomeForm((value) => ({ ...value, garageId: value.garageId || loadedGarages[0]?.id || '' }))
        setAccrualForm((value) => ({ ...value, garageId: value.garageId || loadedGarages[0]?.id || '' }))
        setMeterForm((value) => ({ ...value, garageId: value.garageId || loadedGarages[0]?.id || '' }))
        return loadedGarages
      } catch (caught) {
        if (!controller.signal.aborted) {
          setError(caught instanceof Error ? caught.message : 'Ошибка.')
        }
      } finally {
        if (!controller.signal.aborted) {
          financeGarageReferencesPromiseRef.current = null
          setFinanceReferenceLoading((value) => value & ~2)
        }
      }
    })()
    financeGarageReferencesPromiseRef.current = request
    return request
  }, [auth.accessToken, dictionaryClient])

  useEffect(() => {
    financeReferenceBundleGenerationRef.current += 1
    const referenceBundleGeneration = financeReferenceBundleGenerationRef.current
    financeReferencesControllerRef.current?.abort()
    financeReferencesControllerRef.current = new AbortController()
    financeReferenceBundleLoadedRef.current = false
    financeReferenceBundlePromiseRef.current = null
    financeGarageReferencesRef.current = null
    financeGarageReferencesPromiseRef.current = null
    queueMicrotask(() => {
      if (referenceBundleGeneration === financeReferenceBundleGenerationRef.current) {
        setFinanceReferenceLoading(
          (financeReferenceBundlePromiseRef.current ? 1 : 0)
          | (financeGarageReferencesPromiseRef.current ? 2 : 0),
        )
      }
    })
    return () => {
      financeReferenceBundleGenerationRef.current += 1
      financeReferencesControllerRef.current?.abort()
    }
  }, [auth.accessToken, dictionaryClient])

  useEffect(() => {
    let ignore = false
    const controller = new AbortController()
    settingsClient.getPaymentDisplaySettings(auth.accessToken, controller.signal)
      .then((settings) => {
        if (!ignore) {
          setShowAllGarageOperations(settings.showAllGarageOperationsByDefault)
          setShowGarageDebtPeriodByDefault(settings.showGarageDebtPeriodByDefault ?? true)
          setAccrualReasonDisplayMode(normalizeAccrualReasonDisplayMode(settings.accrualReasonDisplayMode))
          return settingsClient.getPayoutMutationSettings(auth.accessToken, controller.signal)
        }
      })
      .then((payoutSettings) => {
        if (!ignore && payoutSettings) {
          setPayoutEditEnabled(payoutSettings.editEnabled)
          setPayoutDeleteEnabled(payoutSettings.deleteEnabled)
          setPaymentDisplaySettingsError(null)
        }
      })
      .catch((caught: unknown) => {
        if (!ignore) {
          setShowAllGarageOperations(false)
          setPaymentDisplaySettingsError(caught instanceof Error ? caught.message : 'Не удалось загрузить настройку отображения платежей.')
        }
      })
      .finally(() => {
        if (!ignore) {
          setPaymentDisplaySettingsLoaded(true)
        }
      })

    return () => {
      ignore = true
      controller.abort()
    }
  }, [auth.accessToken, settingsClient])

  useEffect(() => {
    if (paymentDisplaySettingsLoaded && showAllGarageOperations) {
      void ensureFinanceReferenceBundle()
      void ensureFinanceGarageReferences()
    }
  }, [ensureFinanceGarageReferences, ensureFinanceReferenceBundle, paymentDisplaySettingsLoaded, showAllGarageOperations])

  useEffect(() => {
    if (!paymentDisplaySettingsLoaded || !showAllGarageOperations) {
      return
    }

    return scheduleDebouncedRequest({
      delay: 500,
      onStart: () => {
        setFinancePreviewLoading({ operations: true, accruals: true, supplierAccruals: true, meterReadings: true })
        setFinancePreviewFailures({ operations: false, accruals: false, supplierAccruals: false, meterReadings: false })
      },
      request: (signal) => {
        function loadPreview<T>(
          key: keyof FinancePreviewStatuses,
          load: () => Promise<T>,
          applyResult: (result: T) => void,
        ) {
          return Promise.resolve().then(load)
            .then((result) => {
              if (!signal.aborted) applyResult(result)
            })
            .catch(() => {
              if (!signal.aborted) setFinancePreviewFailures((current) => ({ ...current, [key]: true }))
            })
            .finally(() => {
              if (!signal.aborted) setFinancePreviewLoading((current) => ({ ...current, [key]: false }))
            })
        }

        return Promise.all([
          loadPreview('operations', () => financeClient.getOperations(auth.accessToken, financePreviewRequestLimit, signal), setOperations),
          loadPreview('accruals', () => financeClient.getAccruals(auth.accessToken, financePreviewRequestLimit, signal), setAccruals),
          loadPreview('supplierAccruals', () => financeClient.getSupplierAccruals(auth.accessToken, financePreviewRequestLimit, signal), setSupplierAccruals),
          loadPreview('meterReadings', () => financeClient.getMeterReadings(auth.accessToken, financePreviewRequestLimit, signal), setMeterReadings),
        ])
      },
      onSuccess: () => undefined,
      onError: () => {
        setFinancePreviewFailures({ operations: true, accruals: true, supplierAccruals: true, meterReadings: true })
        setFinancePreviewLoading({ operations: false, accruals: false, supplierAccruals: false, meterReadings: false })
      },
    })
  }, [auth.accessToken, financeClient, financePreviewReloadRevision, paymentDisplaySettingsLoaded, showAllGarageOperations])

  useEffect(() => {
    return scheduleDelayedAction(() => {
      setFinanceFilter((value) => (value.search === financeSearchInput ? value : { ...value, search: financeSearchInput }))
    }, 350)
  }, [financeSearchInput])

  const loadFinanceWorkbench = useCallback(async (section: FinanceSectionKey, offset: number, limit: number, refreshSummary = false) => {
    financeWorkbenchControllerRef.current?.abort()
    const controller = new AbortController()
    financeWorkbenchControllerRef.current = controller
    const requestId = financeWorkbenchRequests.begin()
    setFinanceContextMenu(null)
    setError(null)
    if (financePeriodError) {
      setWorkbenchLoading(false)
      return
    }
    setWorkbenchLoading(true)
    try {
      const params = {
        monthFrom: financeFilter.monthFrom,
        monthTo: financeFilter.monthTo,
        search: financeFilter.search,
        includeCanceled: financeFilter.includeCanceled,
        offset,
        limit,
      }
      const missingMeterMonth = financeFilter.monthFrom || meterForm.accountingMonth
      const activePagePromise: Promise<FinancePagedResult<FinanceRecord>> = section === 'income'
        ? financeClient.getOperationsPage(auth.accessToken, { ...params, operationKind: 'income' }, controller.signal) as Promise<FinancePagedResult<FinanceRecord>>
        : section === 'expense'
          ? financeClient.getOperationsPage(auth.accessToken, { ...params, operationKind: 'expense' }, controller.signal) as Promise<FinancePagedResult<FinanceRecord>>
          : section === 'accruals'
            ? financeClient.getAccrualsPage(auth.accessToken, params, controller.signal) as Promise<FinancePagedResult<FinanceRecord>>
            : section === 'supplierAccruals'
              ? financeClient.getSupplierAccrualsPage(auth.accessToken, params, controller.signal) as Promise<FinancePagedResult<FinanceRecord>>
              : financeClient.getMeterReadingsPage(auth.accessToken, params, controller.signal) as Promise<FinancePagedResult<FinanceRecord>>
      const missingMeterReadingsPromise = section === 'meterReadings'
        ? financeClient.getMissingMeterReadings(auth.accessToken, { accountingMonth: missingMeterMonth, search: financeFilter.search, limit: financeScreenRequestLimit }, controller.signal)
        : Promise.resolve(null)
      const summaryKey = JSON.stringify([financeFilter.monthFrom, financeFilter.monthTo, financeFilter.search])
      let summaryPromise = financeSummaryCacheRef.current?.key === summaryKey && !refreshSummary
        ? financeSummaryCacheRef.current.promise
        : null
      if (!summaryPromise) {
        summaryPromise = financeClient.getSummary(auth.accessToken, { monthFrom: financeFilter.monthFrom, monthTo: financeFilter.monthTo, search: financeFilter.search }, controller.signal)
        financeSummaryCacheRef.current = { key: summaryKey, promise: summaryPromise }
        void summaryPromise.catch(() => {
          if (financeSummaryCacheRef.current?.promise === summaryPromise) {
            financeSummaryCacheRef.current = null
          }
        })
      }
      const secondaryResults = Promise.allSettled([missingMeterReadingsPromise, summaryPromise])
      const activePage = await activePagePromise

      if (!financeWorkbenchRequests.isLatest(requestId)) {
        return
      }

      setFinanceSectionCounts((current) => ({ ...current, [section]: activePage.totalCount }))
      setFinancePage(activePage)
      setWorkbenchLoaded(true)
      setWorkbenchLoading(false)

      const [missingMeterReadingsResult, summaryResult] = await secondaryResults
      if (!financeWorkbenchRequests.isLatest(requestId)) {
        return
      }

      if (summaryResult.status === 'fulfilled') {
        const loadedSummary = summaryResult.value
        setFinanceSectionCounts((current) => ({
          income: loadedSummary.incomeCount ?? (section === 'income' ? activePage.totalCount : current.income),
          expense: loadedSummary.expenseCount ?? (section === 'expense' ? activePage.totalCount : current.expense),
          accruals: loadedSummary.accrualCount,
          supplierAccruals: loadedSummary.supplierAccrualCount ?? (section === 'supplierAccruals' ? activePage.totalCount : current.supplierAccruals),
          meterReadings: loadedSummary.meterReadingCount,
        }))
        setSummary(loadedSummary)
      } else {
        setError(summaryResult.reason instanceof Error ? summaryResult.reason.message : 'Не удалось загрузить сводные показатели платежей.')
      }

      if (missingMeterReadingsResult.status === 'fulfilled') {
        if (missingMeterReadingsResult.value) {
          setMissingMeterReadings(missingMeterReadingsResult.value)
        }
      } else {
        setError(missingMeterReadingsResult.reason instanceof Error ? missingMeterReadingsResult.reason.message : 'Не удалось загрузить список отсутствующих показаний.')
      }
    } catch (caught) {
      if (financeWorkbenchRequests.isLatest(requestId)) {
        setWorkbenchLoaded(true)
        setError(caught instanceof Error ? caught.message : 'Не удалось загрузить страницу платежей.')
      }
    } finally {
      if (financeWorkbenchRequests.isLatest(requestId)) {
        setWorkbenchLoading(false)
      }
    }
  }, [auth.accessToken, financeClient, financeFilter.monthFrom, financeFilter.monthTo, financeFilter.search, financeFilter.includeCanceled, financePeriodError, financeWorkbenchRequests, meterForm.accountingMonth])

  function refreshFinanceWorkbenchAfterSave(section: FinanceSectionKey, offset = financePage.offset) {
    void loadFinanceWorkbench(section, offset, financePage.limit, true)
    setFinancePreviewReloadRevision((value) => value + 1)
    setPaymentsPrototypeRefreshRevision((value) => value + 1)
  }

  useEffect(() => {
    if (!paymentDisplaySettingsLoaded || !showAllGarageOperations) {
      financeWorkbenchControllerRef.current?.abort()
      return
    }

    // eslint-disable-next-line react-hooks/set-state-in-effect
    void loadFinanceWorkbench(activeFinanceSection, 0, financePage.limit)
    return () => financeWorkbenchControllerRef.current?.abort()
  }, [activeFinanceSection, financePage.limit, financeReloadRevision, loadFinanceWorkbench, paymentDisplaySettingsLoaded, showAllGarageOperations])

  async function searchIncomeGarages() {
    const query = incomeGarageSearch.trim()
    await runSaving('income-garage-search', async () => {
      const controller = financeReferencesControllerRef.current!
      const foundGarages = await dictionaryClient.getGarages(auth.accessToken, query || undefined, dictionaryScreenRequestLimit, false, controller.signal)
      if (controller.signal.aborted) return
      setIncomeGarageOptions(foundGarages)
      setIncomeForm((value) => ({
        ...value,
        garageId: foundGarages.some((garage) => garage.id === value.garageId) ? value.garageId : foundGarages[0]?.id ?? '',
      }))
      setIncomeGarageSearchStatus(formatFinanceIncomeGarageSearchStatus(foundGarages.length, Boolean(query)))
    })
  }

  function getIncomeEditChangePreview(record: FinancialOperationDto, request: CreateIncomeOperationRequest) {
    const changes: ChangePreview[] = []
    appendChangePreview(changes, 'Гараж', formatFinanceGarageReference(record.garageId, record.garageNumber, incomeGarageOptions), formatFinanceGarageReference(request.garageId, request.garageId === record.garageId ? record.garageNumber : null, incomeGarageOptions))
    appendChangePreview(changes, 'Вид поступления', formatFinanceReference(record.incomeTypeId, record.incomeTypeName, incomeTypes), formatFinanceReference(request.incomeTypeId, request.incomeTypeId === record.incomeTypeId ? record.incomeTypeName : null, incomeTypes))
    appendChangePreview(changes, 'Дата поступления', formatChangeDate(record.operationDate), formatChangeDate(request.operationDate))
    appendChangePreview(changes, 'Месяц поступления', formatMonth(record.accountingMonth), formatMonth(request.accountingMonth))
    appendChangePreview(changes, 'Сумма', formatChangeMoney(record.amount), formatChangeMoney(request.amount))
    appendChangePreview(changes, 'Документ', formatChangeText(record.documentNumber), formatChangeText(request.documentNumber))
    appendChangePreview(changes, 'Комментарий', formatChangeText(record.comment), formatChangeText(request.comment))
    return changes
  }

  function getExpenseEditChangePreview(record: FinancialOperationDto, request: CreateExpenseOperationRequest) {
    const changes: ChangePreview[] = []
    appendChangePreview(changes, 'Поставщик', formatFinanceReference(record.supplierId, record.supplierName, suppliers), formatFinanceReference(request.supplierId, request.supplierId === record.supplierId ? record.supplierName : null, suppliers))
    appendChangePreview(changes, 'Услуга', formatFinanceReference(record.expenseTypeId, record.expenseTypeName, expenseTypes), formatFinanceReference(request.expenseTypeId, request.expenseTypeId === record.expenseTypeId ? record.expenseTypeName : null, expenseTypes))
    appendChangePreview(changes, 'Источник выплаты', record.expensePaymentSource === 'cash' || (!record.expensePaymentSource && record.expensePaymentType === 'without_receipt') ? 'Касса' : 'Банк', request.expensePaymentSource === 'cash' ? 'Касса' : 'Банк')
    appendChangePreview(changes, 'Тип выплаты', formatExpensePaymentType(record.expensePaymentType), formatExpensePaymentType(request.expensePaymentType))
    appendChangePreview(
      changes,
      'Фонд расходования',
      formatChangeText(record.expenseFundName),
      formatChangeText(suppliers.find((supplier) => supplier.expenseFundId === request.expenseFundId)?.expenseFundName ?? request.expenseFundId),
    )
    appendChangePreview(changes, 'Дата выплаты', formatChangeDate(record.operationDate), formatChangeDate(request.operationDate))
    appendChangePreview(changes, 'Месяц выплаты', formatMonth(record.accountingMonth), formatMonth(request.accountingMonth))
    appendChangePreview(changes, 'Сумма', formatChangeMoney(record.amount), formatChangeMoney(request.amount))
    appendChangePreview(changes, 'Документ', formatChangeText(record.documentNumber), formatChangeText(request.documentNumber))
    appendChangePreview(changes, 'Комментарий', formatChangeText(record.comment), formatChangeText(request.comment))
    return changes
  }

  function getAccrualEditChangePreview(record: AccrualDto, request: CreateAccrualRequest) {
    const changes: ChangePreview[] = []
    appendChangePreview(changes, 'Гараж', formatFinanceGarageReference(record.garageId, record.garageNumber, incomeGarageOptions), formatFinanceGarageReference(request.garageId, request.garageId === record.garageId ? record.garageNumber : null, incomeGarageOptions))
    appendChangePreview(changes, 'Вид начисления', formatFinanceReference(record.incomeTypeId, record.incomeTypeName, incomeTypes), formatFinanceReference(request.incomeTypeId, request.incomeTypeId === record.incomeTypeId ? record.incomeTypeName : null, incomeTypes))
    appendChangePreview(changes, 'Месяц начисления', formatMonth(record.accountingMonth), formatMonth(request.accountingMonth))
    appendChangePreview(changes, 'Сумма', formatChangeMoney(record.amount), formatChangeMoney(request.amount))
    appendChangePreview(changes, 'Источник', formatAccrualSource(record.source), formatAccrualSource(request.source))
    appendChangePreview(changes, 'Комментарий', formatChangeText(record.comment), formatChangeText(request.comment))
    return changes
  }

  function getSupplierAccrualEditChangePreview(record: SupplierAccrualDto, request: CreateSupplierAccrualRequest) {
    const changes: ChangePreview[] = []
    appendChangePreview(changes, 'Поставщик', formatFinanceReference(record.supplierId, record.supplierName, suppliers), formatFinanceReference(request.supplierId, request.supplierId === record.supplierId ? record.supplierName : null, suppliers))
    appendChangePreview(changes, 'Вид начисления', formatFinanceReference(record.expenseTypeId, record.expenseTypeName, expenseTypes), formatFinanceReference(request.expenseTypeId, request.expenseTypeId === record.expenseTypeId ? record.expenseTypeName : null, expenseTypes))
    appendChangePreview(changes, 'Месяц начисления', formatMonth(record.accountingMonth), formatMonth(request.accountingMonth))
    appendChangePreview(changes, 'Сумма', formatChangeMoney(record.amount), formatChangeMoney(request.amount))
    appendChangePreview(changes, 'Источник', formatAccrualSource(record.source), formatAccrualSource(request.source))
    appendChangePreview(changes, 'Документ', formatChangeText(record.documentNumber), formatChangeText(request.documentNumber))
    appendChangePreview(changes, 'Комментарий', formatChangeText(record.comment), formatChangeText(request.comment))
    return changes
  }

  async function confirmPendingFinanceEdit() {
    if (!pendingFinanceEditConfirmation) {
      return
    }

    const pending = pendingFinanceEditConfirmation
    const saved = await runSaving(pending.kind, async () => {
      if (pending.kind === 'income') {
        await financeClient.updateIncome(auth.accessToken, pending.recordId, pending.request as CreateIncomeOperationRequest)
        setIncomeForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '' }))
        refreshFinanceWorkbenchAfterSave('income')
      } else if (pending.kind === 'expense') {
        await financeClient.updateExpense(auth.accessToken, pending.recordId, pending.request as CreateExpenseOperationRequest)
        setExpenseForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '', confirmNegativeFundBalance: false }))
        refreshFinanceWorkbenchAfterSave('expense')
      } else if (pending.kind === 'accrual') {
        await financeClient.updateAccrual(auth.accessToken, pending.recordId, pending.request as CreateAccrualRequest)
        setAccrualForm((value) => ({ ...value, amount: 0, comment: '' }))
        refreshFinanceWorkbenchAfterSave('accruals')
      } else {
        await financeClient.updateSupplierAccrual(auth.accessToken, pending.recordId, pending.request as CreateSupplierAccrualRequest)
        setSupplierAccrualForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '' }))
        refreshFinanceWorkbenchAfterSave('supplierAccruals')
      }
    })
    if (saved) {
      setPendingFinanceEditConfirmation(null)
      closeFinanceEditor({ skipConfirmation: true })
    }
  }

  async function saveIncome(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canWritePayments) {
      setError('Для записи платежей нужно право payments.write.')
      return
    }

    const request: CreateIncomeOperationRequest = {
      garageId: incomeForm.garageId,
      incomeTypeId: incomeForm.incomeTypeId,
      operationDate: incomeForm.operationDate,
      accountingMonth: incomeForm.accountingMonth,
      amount: incomeForm.amount,
      documentNumber: incomeForm.documentNumber,
      comment: incomeForm.comment,
    }
    const errors = getIncomeValidationErrors(request)
    if (errors.length > 0) {
      setError(null)
      setIncomeValidationErrors(errors)
      return
    }

    setIncomeValidationErrors([])
    if (financeEditor?.mode === 'edit' && financeEditor.record && 'operationKind' in financeEditor.record) {
      request.expectedVersion = financeEditor.record.version
      const changes = getIncomeEditChangePreview(financeEditor.record, request)
      if (changes.length === 0) {
        closeFinanceEditor({ skipConfirmation: true })
        return
      }

      setPendingFinanceEditConfirmation({
        kind: 'income',
        recordId: financeEditor.record.id,
        objectName: `${financeEditor.record.incomeTypeName ?? 'Поступление'} · ${formatFinanceGarageLabel(financeEditor.record.garageNumber)} · ${formatChangeMoney(financeEditor.record.amount)}`,
        request,
        changes,
      })
      return
    }

    const saved = await runSaving('income', async () => {
      await financeClient.createIncome(auth.accessToken, request)
      setIncomeForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '' }))
      refreshFinanceWorkbenchAfterSave('income')
    })
    if (saved) {
      closeFinanceEditor({ skipConfirmation: true })
    }
  }

  async function saveExpense(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canWritePayments) {
      setError('Для записи платежей нужно право payments.write.')
      return
    }

    const request: CreateExpenseOperationRequest = {
      supplierId: expenseForm.supplierId,
      expenseTypeId: expenseForm.expenseTypeId,
      expensePaymentType: expenseForm.expensePaymentType,
      expensePaymentSource: expenseForm.expensePaymentSource,
      expenseFundId: expenseForm.expenseFundId || undefined,
      ...(expenseForm.expensePaymentSource === 'bank' && expenseForm.confirmNegativeFundBalance ? { confirmNegativeFundBalance: true } : {}),
      operationDate: expenseForm.operationDate,
      accountingMonth: expenseForm.accountingMonth,
      amount: expenseForm.amount,
      documentNumber: expenseForm.documentNumber,
      comment: expenseForm.comment,
    }
    const errors = getExpenseValidationErrors(request)
    if (errors.length > 0) {
      setError(null)
      setExpenseValidationErrors(errors)
      return
    }

    setExpenseValidationErrors([])
    if (financeEditor?.mode === 'edit' && financeEditor.record && 'operationKind' in financeEditor.record) {
      const changes = getExpenseEditChangePreview(financeEditor.record, request)
      if (changes.length === 0) {
        closeFinanceEditor({ skipConfirmation: true })
        return
      }

      setPendingFinanceEditConfirmation({
        kind: 'expense',
        recordId: financeEditor.record.id,
        objectName: `${financeEditor.record.expenseTypeName ?? 'Выплата'} · ${financeEditor.record.supplierName ?? financeEditor.record.counterpartyName ?? 'Получатель не указан'} · ${formatChangeMoney(financeEditor.record.amount)}`,
        request,
        changes,
      })
      return
    }

    const saved = await runSaving('expense', async () => {
      await financeClient.createExpense(auth.accessToken, request)
      setExpenseForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '', confirmNegativeFundBalance: false }))
      refreshFinanceWorkbenchAfterSave('expense')
    })
    if (saved) {
      closeFinanceEditor({ skipConfirmation: true })
    }
  }

  async function saveAccrual(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canWritePayments) {
      setError('Для записи платежей нужно право payments.write.')
      return
    }

    const request: CreateAccrualRequest = {
      garageId: accrualForm.garageId,
      incomeTypeId: accrualForm.incomeTypeId,
      accountingMonth: accrualForm.accountingMonth,
      amount: accrualForm.amount,
      source: accrualForm.source,
      comment: accrualForm.comment,
      ...(financeEditor?.mode === 'edit' && financeEditor.record && 'incomeTypeId' in financeEditor.record && !('operationKind' in financeEditor.record)
        ? { irregularPaymentId: financeEditor.record.irregularPaymentId, basis: financeEditor.record.basis }
        : {}),
    }
    const errors = getAccrualValidationErrors(request)
    if (errors.length > 0) {
      setError(null)
      setAccrualValidationErrors(errors)
      return
    }

    setAccrualValidationErrors([])
    if (financeEditor?.mode === 'edit' && financeEditor.record && 'incomeTypeId' in financeEditor.record && !('operationKind' in financeEditor.record)) {
      const changes = getAccrualEditChangePreview(financeEditor.record, request)
      if (changes.length === 0) {
        closeFinanceEditor({ skipConfirmation: true })
        return
      }

      setPendingFinanceEditConfirmation({
        kind: 'accrual',
        recordId: financeEditor.record.id,
        objectName: `${financeEditor.record.incomeTypeName} · ${formatFinanceGarageLabel(financeEditor.record.garageNumber)} · ${formatChangeMoney(financeEditor.record.amount)}`,
        request,
        changes,
      })
      return
    }

    const saved = await runSaving('accrual', async () => {
      await financeClient.createAccrual(auth.accessToken, request)
      setAccrualForm((value) => ({ ...value, amount: 0, comment: '' }))
      refreshFinanceWorkbenchAfterSave('accruals')
    })
    if (saved) {
      closeFinanceEditor({ skipConfirmation: true })
    }
  }

  async function saveSupplierAccrual(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canWritePayments) {
      setError('Для записи платежей нужно право payments.write.')
      return
    }

    const request: CreateSupplierAccrualRequest = {
      supplierId: supplierAccrualForm.supplierId,
      expenseTypeId: supplierAccrualForm.expenseTypeId,
      accountingMonth: supplierAccrualForm.accountingMonth,
      amount: supplierAccrualForm.amount,
      source: supplierAccrualForm.source,
      documentNumber: supplierAccrualForm.documentNumber,
      comment: supplierAccrualForm.comment,
    }
    const errors = getSupplierAccrualValidationErrors(request)
    if (errors.length > 0) {
      setError(null)
      setSupplierAccrualValidationErrors(errors)
      return
    }

    setSupplierAccrualValidationErrors([])
    if (financeEditor?.mode === 'edit' && financeEditor.record && 'supplierId' in financeEditor.record && !('operationKind' in financeEditor.record)) {
      const changes = getSupplierAccrualEditChangePreview(financeEditor.record, request)
      if (changes.length === 0) {
        closeFinanceEditor({ skipConfirmation: true })
        return
      }

      setPendingFinanceEditConfirmation({
        kind: 'supplier-accrual',
        recordId: financeEditor.record.id,
        objectName: `${financeEditor.record.expenseTypeName} · ${financeEditor.record.supplierName} · ${formatChangeMoney(financeEditor.record.amount)}`,
        request,
        changes,
      })
      return
    }

    const saved = await runSaving('supplier-accrual', async () => {
      await financeClient.createSupplierAccrual(auth.accessToken, request)
      setSupplierAccrualForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '' }))
      refreshFinanceWorkbenchAfterSave('supplierAccruals')
    })
    if (saved) {
      closeFinanceEditor({ skipConfirmation: true })
    }
  }

  const supplierAccrualServiceSelect = (
    <SelectControl aria-label="Услуга начисления поставщику" required value={supplierAccrualForm.expenseTypeId}
      options={accrualServiceOptions.length ? accrualServiceOptions : [{ value: '', label: 'Для поставщика услуга не настроена' }]}
      onChange={(expenseTypeId) => {
        setSupplierAccrualForm((current) => ({ ...current, expenseTypeId }))
        setSupplierAccrualValidationErrors([])
      }}
      disabled={accrualServiceOptions.length <= 1} />
  )
  const supplierExpenseServiceSelect = (
    <SelectControl aria-label="Услуга выплаты" required value={expenseForm.expenseTypeId}
      options={expenseServiceOptions.length ? expenseServiceOptions : [{ value: '', label: 'Услуга не настроена' }]}
      onChange={(expenseTypeId) => {
        const expenseFundId = expenseServiceOptions.find((item) => item.value === expenseTypeId)?.fundId ?? ''
        setExpenseForm((current) => ({ ...current, expenseTypeId, expenseFundId, confirmNegativeFundBalance: false }))
      }}
      disabled={expenseServiceOptions.length <= 1} />
  )

  function selectSupplierForAccrual(supplierId: string) {
    const supplier = suppliers.find((item) => item.id === supplierId)
    setSupplierAccrualForm((value) => ({
      ...value,
      supplierId,
      expenseTypeId: getSupplierAccrualExpenseType(supplier, expenseTypes)?.id ?? '',
    }))
    setSupplierAccrualValidationErrors([])
  }

  async function saveSupplierGroupSalaryAccruals(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (salarySubmissionRef.current) return
    if (!canWritePayments) {
      setError('Для начисления зарплаты нужно право payments.write.')
      return
    }

    const request: GenerateSupplierGroupSalaryAccrualsRequest = {
      supplierGroupId: salaryForm.supplierGroupId,
      accountingMonth: salaryForm.accountingMonth,
      amount: salaryForm.amount,
      documentNumber: salaryForm.documentNumber,
      comment: salaryForm.comment,
    }
    const errors = getSupplierGroupSalaryValidationErrors(request)
    if (errors.length > 0) {
      setError(null)
      setSalaryValidationErrors(errors)
      return
    }

    setSalaryValidationErrors([])
    salarySubmissionRef.current = true
    const saved = await runSaving('salary-accruals', async () => {
      const result = await financeClient.generateSupplierGroupSalaryAccruals(auth.accessToken, request)
      setSupplierAccruals((items) => [...result.createdAccruals, ...items])
      setSalaryStatus(`Создано ${result.createdCount}, пропущено ${result.skippedCount}`)
      setSalaryForm((value) => ({ ...value, amount: 0, documentNumber: '', comment: '' }))
      refreshFinanceWorkbenchAfterSave('supplierAccruals', 0)
    })
    salarySubmissionRef.current = false
    if (saved) {
      closeFinanceEditor({ skipConfirmation: true })
      setActiveFinanceSection('supplierAccruals')
    }
  }

  async function saveMeterReading(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canWritePayments) {
      setError('Для записи платежей нужно право payments.write.')
      return
    }

    const request: CreateMeterReadingRequest = {
      garageId: meterForm.garageId,
      meterKind: meterForm.meterKind,
      accountingMonth: meterForm.accountingMonth,
      readingDate: meterForm.readingDate,
      currentValue: meterForm.currentValue,
      comment: meterForm.comment,
    }
    const errors = getMeterReadingValidationErrors(request)
    if (errors.length > 0) {
      setError(null)
      setMeterValidationErrors(errors)
      return
    }

    setMeterValidationErrors([])
    const saved = await runSaving('meter-reading', async () => {
      if (financeEditor?.mode === 'edit' && financeEditor.record && 'meterKind' in financeEditor.record) {
        await financeClient.updateMeterReading(auth.accessToken, financeEditor.record.id, request)
      } else {
        await financeClient.createMeterReading(auth.accessToken, request)
      }
      setMeterForm((value) => ({ ...value, currentValue: 0, comment: '' }))
      refreshFinanceWorkbenchAfterSave('meterReadings')
    })
    if (saved) {
      closeFinanceEditor({ skipConfirmation: true })
    }
  }

  function openAccrualBreakdown(value: AccrualBreakdown) {
    setAccrualBreakdown(value)
  }

  function handleAccrualBreakdownKeyDown(event: KeyboardEvent<HTMLElement>, value: AccrualBreakdown) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      openAccrualBreakdown(value)
    }
  }

  function openCancelFinanceDialog(section: FinanceSectionKey, record: FinanceRecord, trigger?: HTMLElement | null) {
    if (!canWritePayments) {
      setError('Для отмены платежей, начислений и показаний нужно право payments.write.')
      return
    }

    cancelFinanceTriggerRef.current = trigger ?? null
    setError(null)
    setCancelFinanceReasonError(null)
    setCancelFinanceTarget({ section, record, reason: '' })
  }

  function getCancelFinanceSavingScope(target: CancelFinanceTarget) {
    if (target.section === 'income' || target.section === 'expense') {
      return `cancel-${target.record.id}`
    }
    if (target.section === 'accruals') {
      return `cancel-accrual-${target.record.id}`
    }
    if (target.section === 'supplierAccruals') {
      return `cancel-supplier-accrual-${target.record.id}`
    }
    return `cancel-meter-reading-${target.record.id}`
  }

  function getRestoreFinanceSavingScope(target: RestoreFinanceTarget) {
    if (target.section === 'income' || target.section === 'expense') {
      return `restore-finance-operation-${target.record.id}`
    }
    if (target.section === 'accruals') {
      return `restore-finance-accrual-${target.record.id}`
    }
    if (target.section === 'supplierAccruals') {
      return `restore-finance-supplier-accrual-${target.record.id}`
    }
    return `restore-finance-meter-reading-${target.record.id}`
  }

  function getCancelFinanceTitle(target: CancelFinanceTarget) {
    if (target.section === 'income') {
      return 'Отменить поступление?'
    }
    if (target.section === 'expense') {
      return 'Отменить выплату?'
    }
    if (target.section === 'accruals') {
      return 'Отменить начисление владельцу?'
    }
    if (target.section === 'supplierAccruals') {
      return 'Отменить начисление поставщику?'
    }
    return 'Отменить показание счетчика?'
  }

  function getRestoreFinanceTitle(target: RestoreFinanceTarget) {
    if (target.section === 'income') {
      return 'Вернуть поступление?'
    }
    if (target.section === 'expense') {
      return 'Вернуть выплату?'
    }
    if (target.section === 'accruals') {
      return 'Вернуть начисление владельцу?'
    }
    if (target.section === 'supplierAccruals') {
      return 'Вернуть начисление поставщику?'
    }
    return 'Вернуть показание счетчика?'
  }

  function getCancelFinanceObjectLabel(target: { record: FinanceRecord }) {
    const record = target.record
    if ('operationKind' in record) {
      const name = record.operationKind === 'income' ? record.incomeTypeName : record.expenseTypeName
      const counterparty = record.operationKind === 'income' ? formatFinanceGarageLabel(record.garageNumber) : record.supplierName ?? record.counterpartyName
      return `${name ?? 'Операция'} · ${counterparty ?? 'контрагент не указан'} · ${formatMoney(record.amount)}`
    }
    if ('meterKind' in record) {
      return `${getFinanceMeterKindLabel(record.meterKind)} · ${formatFinanceGarageLabel(record.garageNumber)} · ${formatMonth(record.accountingMonth)}`
    }
    if ('supplierName' in record) {
      const recipient = record.supplierName ?? ('counterpartyName' in record ? record.counterpartyName : null) ?? 'Получатель не указан'
      return `${record.expenseTypeName} · ${recipient} · ${formatMoney(record.amount)}`
    }
    return `${record.basis ?? record.incomeTypeName} · ${formatFinanceGarageLabel(record.garageNumber)} · ${formatMoney(record.amount)}`
  }

  async function confirmRestoreFinanceRecord() {
    if (!restoreFinanceTarget) {
      return
    }

    const target = restoreFinanceTarget
    const saved = await runSaving(getRestoreFinanceSavingScope(target), async () => {
      if (target.section === 'income' || target.section === 'expense') {
        const operation = target.record as FinancialOperationDto
        await financeClient.restoreOperation(auth.accessToken, operation.id)
        refreshFinanceWorkbenchAfterSave(operation.operationKind)
      } else if (target.section === 'accruals') {
        await financeClient.restoreAccrual(auth.accessToken, target.record.id)
        refreshFinanceWorkbenchAfterSave('accruals')
      } else if (target.section === 'supplierAccruals') {
        await financeClient.restoreSupplierAccrual(auth.accessToken, target.record.id)
        refreshFinanceWorkbenchAfterSave('supplierAccruals')
      } else {
        await financeClient.restoreMeterReading(auth.accessToken, target.record.id)
        refreshFinanceWorkbenchAfterSave('meterReadings')
      }
    })

    if (saved) {
      closeRestoreFinanceDialog()
    }
  }

  async function confirmCancelFinanceRecord() {
    if (!cancelFinanceTarget) {
      return
    }

    const reason = cancelFinanceTarget.reason.trim()
    if (actionCommentsRequired && !reason) {
      setCancelFinanceReasonError('Укажите причину отмены.')
      return
    }

    const target = cancelFinanceTarget
    const saved = await runSaving(getCancelFinanceSavingScope(target), async () => {
      if (target.section === 'income' || target.section === 'expense') {
        const operation = target.record as FinancialOperationDto
        await financeClient.cancelOperation(auth.accessToken, operation.id, { reason, expectedVersion: operation.version })
        refreshFinanceWorkbenchAfterSave(operation.operationKind)
      } else if (target.section === 'accruals') {
        await financeClient.cancelAccrual(auth.accessToken, target.record.id, { reason })
        refreshFinanceWorkbenchAfterSave('accruals')
      } else if (target.section === 'supplierAccruals') {
        await financeClient.cancelSupplierAccrual(auth.accessToken, target.record.id, { reason })
        refreshFinanceWorkbenchAfterSave('supplierAccruals')
      } else {
        await financeClient.cancelMeterReading(auth.accessToken, target.record.id, { reason })
        refreshFinanceWorkbenchAfterSave('meterReadings')
      }
    })

    if (saved) {
      closeCancelFinanceDialog()
    }
  }

  async function runSaving(scope: string, action: () => Promise<void>) {
    setSaving(scope)
    setError(null)
    try {
      await action()
      return true
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Не удалось сохранить финансовую операцию.')
      return false
    } finally {
      setSaving(null)
    }
  }

  async function openFinanceEditor(section: FinanceEditorKey, record?: FinanceRecord, trigger?: HTMLElement | null) {
    if (!canWritePayments) {
      setFinanceContextMenu(null)
      setError('Для записи платежей нужно право payments.write.')
      return
    }

    const [bundleReady, garageReferences] = await Promise.all([
      section !== 'meterReadings' ? ensureFinanceReferenceBundle() : true,
      section === 'income' || section === 'accruals' || section === 'meterReadings' ? ensureFinanceGarageReferences() : [],
    ])
    if (!bundleReady || !garageReferences) {
      return
    }
    const defaultGarageId = garageReferences[0]?.id || ''

    financeEditorTriggerRef.current = trigger ?? null
    setError(null)
    setSalaryStatus(null)
    setIncomeValidationErrors([])
    setExpenseValidationErrors([])
    setAccrualValidationErrors([])
    setSupplierAccrualValidationErrors([])
    setSalaryValidationErrors([])
    setMeterValidationErrors([])
    let initialSnapshot = ''
    if (record && section === 'income' && 'operationKind' in record) {
      if (record.garageId) {
        const garageId = record.garageId
        setIncomeGarageOptions((items) => (items.some((garage) => garage.id === garageId)
          ? items
          : [{
              id: garageId,
              version: '',
              number: record.garageNumber ?? 'без номера',
              ownerId: null,
              ownerName: record.ownerName,
              ownerPhone: null,
              peopleCount: 0,
              floorCount: 0,
              startingBalance: 0,
              startingOverdueDebt: 0,
              balance: 0,
              overdueDebt: 0,
              initialWaterMeterValue: null,
              initialElectricityMeterValue: null,
              comment: null,
              isArchived: false,
            }, ...items]))
      }
      const nextForm = {
        garageId: record.garageId ?? '',
        incomeTypeId: record.incomeTypeId ?? '',
        operationDate: record.operationDate,
        accountingMonth: record.accountingMonth,
        amount: record.amount,
        documentNumber: record.documentNumber ?? '',
        comment: record.comment ?? '',
      }
      setIncomeForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (!record && section === 'income') {
      const nextForm = { ...incomeForm, garageId: incomeForm.garageId || defaultGarageId, amount: 0, documentNumber: '', comment: '' }
      setIncomeForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (record && section === 'expense' && 'operationKind' in record) {
      const nextForm = {
        supplierId: record.supplierId ?? '',
        expenseTypeId: record.expenseTypeId ?? '',
        expensePaymentType: record.expensePaymentType ?? 'with_receipt',
        expensePaymentSource: record.expensePaymentSource ?? (record.expensePaymentType === 'without_receipt' ? 'cash' : 'bank'),
        expenseFundId: record.expenseFundId ?? suppliers.find((supplier) => supplier.id === record.supplierId)?.expenseFundId ?? '',
        confirmNegativeFundBalance: false,
        operationDate: record.operationDate,
        accountingMonth: record.accountingMonth,
        amount: record.amount,
        documentNumber: record.documentNumber ?? '',
        comment: record.comment ?? '',
      }
      setExpenseForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (!record && section === 'expense') {
      const nextForm = { ...expenseForm, amount: 0, documentNumber: '', comment: '', confirmNegativeFundBalance: false }
      setExpenseForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (record && section === 'accruals' && 'incomeTypeId' in record && !('operationKind' in record)) {
      const editableSource: 'manual' | 'regular' = record.source === 'regular' ? 'regular' : 'manual'
      const nextForm = {
        garageId: record.garageId,
        incomeTypeId: record.incomeTypeId,
        accountingMonth: record.accountingMonth,
        amount: record.amount,
        source: editableSource,
        comment: record.comment ?? '',
      }
      setAccrualForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (!record && section === 'accruals') {
      const nextForm = { ...accrualForm, garageId: accrualForm.garageId || defaultGarageId, source: 'manual' as const, amount: 0, comment: '' }
      setAccrualForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (record && section === 'supplierAccruals' && 'supplierId' in record && !('operationKind' in record)) {
      const nextForm = {
        supplierId: record.supplierId,
        expenseTypeId: record.expenseTypeId,
        accountingMonth: record.accountingMonth,
        amount: record.amount,
        source: record.source,
        documentNumber: record.documentNumber ?? '',
        comment: record.comment ?? '',
      }
      setSupplierAccrualForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (!record && section === 'supplierAccruals') {
      const nextForm = { ...supplierAccrualForm, source: 'manual' as const, amount: 0, documentNumber: '', comment: '' }
      setSupplierAccrualForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (!record && section === 'supplierGroupSalaryAccruals') {
      const nextForm = { ...salaryForm, amount: 0, documentNumber: '', comment: '' }
      setSalaryForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (record && section === 'meterReadings' && 'meterKind' in record) {
      const nextForm = {
        garageId: record.garageId,
        meterKind: record.meterKind,
        accountingMonth: record.accountingMonth,
        readingDate: record.readingDate,
        currentValue: record.currentValue,
        comment: record.comment ?? '',
      }
      setMeterForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    } else if (!record && section === 'meterReadings') {
      const nextForm = { ...meterForm, garageId: meterForm.garageId || defaultGarageId, currentValue: 0, comment: '' }
      setMeterForm(nextForm)
      initialSnapshot = JSON.stringify(nextForm)
    }
    setFinanceEditorInitialSnapshot(initialSnapshot || getFinanceEditorFormSnapshot(section))
    setFinanceEditor({ section, mode: record ? 'edit' : 'create', record })
  }

  function openFinanceContextMenu(event: MouseEvent<HTMLElement>, section: FinanceSectionKey, record?: FinanceRecord) {
    event.preventDefault()
    event.stopPropagation()
    if (loading) {
      return
    }

    financeContextMenuTriggerRef.current = record ? event.currentTarget : null
    setFinanceContextMenu({ section, record, ...fitContextMenuToViewport(event.clientX, event.clientY) })
  }

  function selectFinanceSection(section: FinanceSectionKey) {
    if (section === activeFinanceSection) {
      return
    }

    financeWorkbenchRequests.invalidate()
    setFinanceContextMenu(null)
    setWorkbenchLoading(true)
    setFinancePage((current) => ({ items: [], totalCount: 0, offset: 0, limit: current.limit }))
    setActiveFinanceSection(section)
  }

  function editJournalEntry(entry: FinancialJournalEntryDto) {
    if (entry.entityType === 'fund_operation') {
      onOpenWorkspaceSection?.('funds')
      return
    }
    if (entry.entityType === 'staff_salary_adjustment') {
      onOpenWorkspaceSection?.('contractors', { contractorTarget: { section: 'staff', displayName: entry.counterparty } })
      return
    }

    const section: FinanceSectionKey | null = entry.entityType === 'financial_operation'
      ? entry.operationType === 'income' ? 'income' : 'expense'
      : entry.entityType === 'accrual'
        ? 'accruals'
        : entry.entityType === 'supplier_accrual'
          ? 'supplierAccruals'
          : null
    if (!section) {
      setError(entry.correctionHint ?? 'Прямое изменение этой строки недоступно.')
      return
    }

    const monthValue = `${entry.operationDate.slice(0, 7)}-01`
    const search = entry.documentNumber ?? entry.counterparty
    setShowAllGarageOperations(true)
    setActiveFinanceSection(section)
    setFinanceSearchInput(search)
    setFinanceFilter({ monthFrom: monthValue, monthTo: monthValue, search, includeCanceled: false })
    setJournalOpen(false)
  }

  async function openRecalculation() {
    setRecalculationOpen(true)
    setRecalculationPreview(null)
    setRecalculationError(null)
    setRecalculationPending(true)
    try {
      const tariffs = await dictionaryClient.getTariffs(auth.accessToken, undefined, 100, false)
      setRecalculationTariffs(tariffs)
    } catch (caught) {
      setRecalculationError(caught instanceof Error ? caught.message : 'Не удалось загрузить тарифы для перерасчёта.')
    } finally {
      setRecalculationPending(false)
    }
  }

  async function previewRecalculation() {
    if (!financeClient.previewRegularAccrualRecalculation) {
      setRecalculationError('Предпросмотр перерасчёта недоступен в этой версии клиента.')
      return
    }
    if (!recalculationForm.incomeTypeId || !recalculationForm.tariffId || !recalculationForm.accountingMonth) {
      setRecalculationError('Выберите вид начисления, тариф и месяц.')
      return
    }
    setRecalculationPending(true)
    setRecalculationError(null)
    try {
      const preview = await financeClient.previewRegularAccrualRecalculation(auth.accessToken, {
        incomeTypeId: recalculationForm.incomeTypeId,
        tariffId: recalculationForm.tariffId,
        accountingMonth: recalculationForm.accountingMonth,
      })
      setRecalculationPreview(preview)
    } catch (caught) {
      setRecalculationPreview(null)
      setRecalculationError(caught instanceof Error ? caught.message : 'Не удалось подготовить предпросмотр перерасчёта.')
    } finally {
      setRecalculationPending(false)
    }
  }

  async function applyRecalculation() {
    if (!financeClient.applyRegularAccrualRecalculation || !recalculationPreview) return
    if (actionCommentsRequired && !recalculationForm.reason.trim()) {
      setRecalculationError('Укажите основание перерасчёта.')
      return
    }
    setRecalculationPending(true)
    setRecalculationError(null)
    try {
      const result = await financeClient.applyRegularAccrualRecalculation(auth.accessToken, {
        incomeTypeId: recalculationPreview.incomeTypeId,
        tariffId: recalculationPreview.tariffId,
        accountingMonth: recalculationPreview.accountingMonth,
        expectedPreviewFingerprint: recalculationPreview.previewFingerprint,
        reason: recalculationForm.reason.trim(),
      })
      setRecalculationPreview(result)
      setFinanceReloadRevision((value) => value + 1)
      setFinancePreviewReloadRevision((value) => value + 1)
    } catch (caught) {
      setRecalculationError(caught instanceof Error ? caught.message : 'Не удалось применить перерасчёт.')
    } finally {
      setRecalculationPending(false)
    }
  }

  function editFinanceRecord(section: FinanceSectionKey, record: FinanceRecord, trigger?: HTMLElement | null) {
    if (loading) {
      return
    }

    setFinanceContextMenu(null)
    financeContextMenuTriggerRef.current = null
    void openFinanceEditor(section, record, trigger)
  }

  function addFinanceRecord(section: FinanceSectionKey) {
    setFinanceContextMenu(null)
    void openFinanceEditor(section)
  }

  function deleteFinanceRecord(section: FinanceSectionKey, record: FinanceRecord) {
    const trigger = financeContextMenuTriggerRef.current
    setFinanceContextMenu(null)
    financeContextMenuTriggerRef.current = null
    openCancelFinanceDialog(section, record, trigger)
  }

  function restoreFinanceRecord(section: FinanceSectionKey, record: FinanceRecord) {
    if (!canWritePayments) {
      setFinanceContextMenu(null)
      setError('Для восстановления платежей, начислений и показаний нужно право payments.write.')
      return
    }

    restoreFinanceTriggerRef.current = financeContextMenuTriggerRef.current
    setFinanceContextMenu(null)
    financeContextMenuTriggerRef.current = null
    setError(null)
    setRestoreFinanceTarget({ section, record })
  }

  function handleFinanceRowKeyDown(event: KeyboardEvent<HTMLElement>, section: FinanceSectionKey, record: FinanceRecord) {
    if (loading) {
      return
    }

    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      editFinanceRecord(section, record, event.currentTarget)
    } else if (event.key === 'ContextMenu' || (event.shiftKey && event.key === 'F10')) {
      event.preventDefault()
      const rect = event.currentTarget.getBoundingClientRect()
      financeContextMenuTriggerRef.current = event.currentTarget
      setFinanceContextMenu({
        section,
        record,
      ...fitContextMenuToViewport(rect.left, rect.top + rect.height / 2),
      })
    }
  }

  function handleFinanceTableAreaKeyDown(event: KeyboardEvent<HTMLElement>) {
    if (loading || event.target !== event.currentTarget || (event.key !== 'ContextMenu' && !(event.shiftKey && event.key === 'F10'))) {
      return
    }

    event.preventDefault()
    const rect = event.currentTarget.getBoundingClientRect()
    financeContextMenuTriggerRef.current = null
    setFinanceContextMenu({
      section: activeFinanceSection,
      ...fitContextMenuToViewport(rect.left, rect.top + Math.min(rect.height, 48)),
    })
  }


  const filteredIncomeOperations = activeFinanceSection === 'income'
    ? (financePage.items as FinancialOperationDto[]).filter((operation) => operation.operationKind === 'income')
    : []
  const filteredExpenseOperations = activeFinanceSection === 'expense'
    ? (financePage.items as FinancialOperationDto[]).filter((operation) => operation.operationKind === 'expense')
    : []
  const filteredAccruals = activeFinanceSection === 'accruals' ? financePage.items as AccrualDto[] : []
  const filteredSupplierAccruals = activeFinanceSection === 'supplierAccruals' ? financePage.items as SupplierAccrualDto[] : []
  const filteredMeterReadings = activeFinanceSection === 'meterReadings' ? financePage.items as MeterReadingDto[] : []

  function getActiveFinanceRowsCount() {
    return financePage.items.length
  }

  function renderFinanceTableHead(section: FinanceSectionKey) {
    return (
      <thead>
        <tr>
          {getFinanceTableHeaders(section).map((header) => (
            <th key={header}>{header}</th>
          ))}
        </tr>
      </thead>
    )
  }

  function renderFinanceTable() {
    if (activeFinanceSection === 'income') {
      return (
        <table className="dictionary-data-table finance-data-table">
          {renderFinanceTableHead('income')}
          <tbody>
            {filteredIncomeOperations.map((operation) => (
              <tr aria-disabled={loading} className="finance-table-row--interactive" key={operation.id} tabIndex={loading ? -1 : 0} onContextMenu={(event) => openFinanceContextMenu(event, 'income', operation)} onClick={(event) => editFinanceRecord('income', operation, event.currentTarget)} onKeyDown={(event) => handleFinanceRowKeyDown(event, 'income', operation)}>
                <td>{formatDateOnly(operation.operationDate)}</td>
                <td>{formatMonth(operation.accountingMonth)}</td>
                <td>{formatFinanceGarageLabel(operation.garageNumber)}</td>
                <td>{getFinanceOptionalText(operation.ownerName)}</td>
                <td>{operation.incomeTypeName}</td>
                <td>{getFinanceOptionalText(operation.documentNumber)}</td>
                <td className="money-income">{formatMoney(operation.amount)}</td>
                <td className={operation.garageDebtAfter !== null ? getDebtClassName(operation.garageDebtAfter) : undefined}>{operation.garageDebtAfter !== null ? formatDebtAmount(operation.garageDebtAfter) : getFinanceFallbackLabel('noData')}</td>
                <td>{getFinanceOptionalText(operation.comment, 'noComment')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )
    }

    if (activeFinanceSection === 'expense') {
      return (
        <table className="dictionary-data-table finance-data-table">
          {renderFinanceTableHead('expense')}
          <tbody>
            {filteredExpenseOperations.map((operation) => (
              <tr aria-disabled={loading} className="finance-table-row--interactive" key={operation.id} tabIndex={loading ? -1 : 0} onContextMenu={(event) => openFinanceContextMenu(event, 'expense', operation)} onClick={(event) => editFinanceRecord('expense', operation, event.currentTarget)} onKeyDown={(event) => handleFinanceRowKeyDown(event, 'expense', operation)}>
                <td>{formatDateOnly(operation.operationDate)}</td>
                <td>{formatMonth(operation.accountingMonth)}</td>
                <td>{getFinanceOptionalText(operation.supplierName ?? operation.counterpartyName)}</td>
                <td>{operation.expenseTypeName}</td>
                <td>{formatExpensePaymentSource(operation.expensePaymentSource, operation.expensePaymentType)} · {formatExpensePaymentType(operation.expensePaymentType)}</td>
                <td>{getFinanceOptionalText(operation.documentNumber)}</td>
                <td className="money-expense">{formatMoney(operation.amount)}</td>
                <td>{operation.supplierDebtAfter !== null ? formatMoney(operation.supplierDebtAfter) : getFinanceFallbackLabel('noData')}</td>
                <td>{getFinanceOptionalText(operation.comment, 'noComment')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )
    }

    if (activeFinanceSection === 'accruals') {
      return (
        <table className="dictionary-data-table finance-data-table">
          {renderFinanceTableHead('accruals')}
          <tbody>
            {filteredAccruals.map((accrual) => (
              <tr aria-disabled={loading} className="finance-table-row--interactive" key={accrual.id} tabIndex={loading ? -1 : 0} onContextMenu={(event) => openFinanceContextMenu(event, 'accruals', accrual)} onClick={(event) => editFinanceRecord('accruals', accrual, event.currentTarget)} onKeyDown={(event) => handleFinanceRowKeyDown(event, 'accruals', accrual)}>
                <td>{formatMonth(accrual.accountingMonth)}</td>
                <td>{accrual.accountingYear ?? '—'}</td>
                <td>{formatFinanceGarageLabel(accrual.garageNumber)}</td>
                <td>{getFinanceOptionalText(accrual.ownerName)}</td>
                <td>{accrual.basis ?? accrual.incomeTypeName}</td>
                <td>{formatAccrualSource(accrual.source)}</td>
                <td className="money-accrual">{formatMoney(accrual.amount)}</td>
                <td>{getFinanceOptionalText(accrual.comment, 'noComment')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )
    }

    if (activeFinanceSection === 'supplierAccruals') {
      return (
        <table className="dictionary-data-table finance-data-table">
          {renderFinanceTableHead('supplierAccruals')}
          <tbody>
            {filteredSupplierAccruals.map((accrual) => (
              <tr aria-disabled={loading} className="finance-table-row--interactive" key={accrual.id} tabIndex={loading ? -1 : 0} onContextMenu={(event) => openFinanceContextMenu(event, 'supplierAccruals', accrual)} onClick={(event) => editFinanceRecord('supplierAccruals', accrual, event.currentTarget)} onKeyDown={(event) => handleFinanceRowKeyDown(event, 'supplierAccruals', accrual)}>
                <td>{formatMonth(accrual.accountingMonth)}</td>
                <td>{accrual.supplierName}</td>
                <td>{accrual.expenseTypeName}</td>
                <td>{formatAccrualSource(accrual.source)}</td>
                <td>{getFinanceOptionalText(accrual.documentNumber)}</td>
                <td className="money-expense">{formatMoney(accrual.amount)}</td>
                <td>{getFinanceOptionalText(accrual.comment, 'noComment')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )
    }

    return (
      <>
        {missingMeterReadings.length > 0 ? (
          <p className="empty-state warning-text" role="status" aria-live="polite">
            Нет показаний за {formatMonth(missingMeterReadings[0].accountingMonth)}: {formatMissingMeterReadings(missingMeterReadings)}
          </p>
        ) : null}
        <table className="dictionary-data-table finance-data-table">
          {renderFinanceTableHead('meterReadings')}
          <tbody>
            {filteredMeterReadings.map((reading) => (
              <tr aria-disabled={loading} className="finance-table-row--interactive" key={reading.id} tabIndex={loading ? -1 : 0} onContextMenu={(event) => openFinanceContextMenu(event, 'meterReadings', reading)} onClick={(event) => editFinanceRecord('meterReadings', reading, event.currentTarget)} onKeyDown={(event) => handleFinanceRowKeyDown(event, 'meterReadings', reading)}>
                <td>{formatMonth(reading.accountingMonth)}</td>
                <td>{formatDateOnly(reading.readingDate)}</td>
                <td>{formatFinanceGarageLabel(reading.garageNumber)}</td>
                <td>{getFinanceMeterKindLabel(reading.meterKind)}</td>
                <td>{reading.previousValue}</td>
                <td>{reading.currentValue}</td>
                <td>
                  {reading.consumption}
                  {reading.hasGapWarning ? <small className="warning-text">{getFinanceFallbackLabel('meterGapWarning')}</small> : null}
                </td>
                <td>{getFinanceOptionalText(reading.comment, 'noComment')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </>
    )
  }

  function handleFinanceEditorSubmit(event: FormEvent<HTMLFormElement>) {
    if (!financeEditor) {
      event.preventDefault()
      return
    }

    if (financeEditor.section === 'income') {
      void saveIncome(event)
      return
    }
    if (financeEditor.section === 'expense') {
      void saveExpense(event)
      return
    }
    if (financeEditor.section === 'accruals') {
      void saveAccrual(event)
      return
    }
    if (financeEditor.section === 'supplierGroupSalaryAccruals') {
      void saveSupplierGroupSalaryAccruals(event)
      return
    }
    if (financeEditor.section === 'supplierAccruals') {
      void saveSupplierAccrual(event)
      return
    }
    void saveMeterReading(event)
  }

  function renderExpenseFundConfirmation() {
    return <NegativeFundBalanceConfirmation
      visible={expenseForm.expensePaymentSource === 'bank' && expenseForm.amount > (expenseService?.fundBalance ?? 0)}
      checked={expenseForm.confirmNegativeFundBalance}
      disabled={saving === 'expense' || !canWritePayments}
      onChange={(checked) => { setExpenseForm({ ...expenseForm, confirmNegativeFundBalance: checked }); setError(null) }} />
  }

  function renderFinanceEditorFields(section: FinanceEditorKey) {
    const financeField = (key: Parameters<typeof getFinanceEditorFieldLabel>[0], children: ReactNode) => (
      <FormField label={getFinanceEditorFieldLabel(key)}>{children}</FormField>
    )

    if (section === 'income') {
      return (
        <>
          <div className="inline-fields">
            <FormField label={getFinanceEditorFieldLabel('incomeGarageSearch')} className="dictionary-search">
              <span className="field-input-with-icon">
                <Search size={16} aria-hidden="true" />
                <input aria-label={getFinanceToolbarLabel('incomeGarageSearch')} placeholder={getFinanceToolbarLabel('incomeGarageSearchPlaceholder')} value={incomeGarageSearch} onChange={(event) => setIncomeGarageSearch(event.target.value)} />
              </span>
            </FormField>
            <button className="icon-button" type="button" aria-label={getFinanceToolbarLabel('incomeGarageSearchSubmit')} disabled={saving === 'income-garage-search'} onClick={() => void searchIncomeGarages()}>
              <Search size={16} aria-hidden="true" />
            </button>
          </div>
          {incomeGarageSearchStatus ? <p className="form-hint" role="status" aria-live="polite">{incomeGarageSearchStatus}</p> : null}
          {financeField('incomeGarage', (
            <SelectControl aria-label="Гараж для поступления" required value={incomeForm.garageId} options={[
              { value: '', label: 'Выберите гараж' },
              ...incomeGarageOptions.map((garage) => ({ value: garage.id, label: garage.ownerName ? `Гараж ${garage.number} - ${garage.ownerName}` : `Гараж ${garage.number}` })),
            ]} onChange={(garageId) => setIncomeForm({ ...incomeForm, garageId })} />
          ))}
          {financeField('incomeType', (
            <SelectControl aria-label="Вид поступления для платежа" required value={incomeForm.incomeTypeId} options={[
              { value: '', label: 'Выберите вид' },
              ...incomeTypes.map((item) => ({ value: item.id, label: item.name })),
            ]} onChange={(incomeTypeId) => setIncomeForm({ ...incomeForm, incomeTypeId })} />
          ))}
          <div className="inline-fields">
            {financeField('incomeDate', <LocalizedDatePicker ariaLabel="Дата поступления" mode="date" value={incomeForm.operationDate} onChange={(operationDate) => setIncomeForm({ ...incomeForm, operationDate })} required />)}
            {financeField('incomeMonth', <LocalizedDatePicker ariaLabel="Месяц поступления" mode="month" value={incomeForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setIncomeForm({ ...incomeForm, accountingMonth: `${accountingMonth}-01` })} required />)}
          </div>
          <div className="inline-fields">
            {financeField('incomeAmount', <MoneyInput aria-label="Сумма поступления" min="0.01" value={incomeForm.amount} onValueChange={(amount) => setIncomeForm({ ...incomeForm, amount })} required />)}
            {financeField('incomeDocument', <input aria-label="Документ поступления" placeholder="Номер документа" value={incomeForm.documentNumber} onChange={(event) => setIncomeForm({ ...incomeForm, documentNumber: event.target.value })} />)}
          </div>
          {financeField('incomeComment', <input aria-label="Комментарий поступления" placeholder="Комментарий платежа" value={incomeForm.comment} onChange={(event) => setIncomeForm({ ...incomeForm, comment: event.target.value })} />)}
          <FormValidationSummary title={getFinanceEditorValidationTitle('income')} items={incomeValidationErrors} />
        </>
      )
    }

    if (section === 'expense') {
      return (
        <>
          {financeField('expensePaymentSource', (
            <SelectControl
              aria-label="Источник выплаты"
              required
              value={expenseForm.expensePaymentSource}
              options={[
                { value: 'bank', label: 'Банк · регулярный поставщик' },
                { value: 'cash', label: 'Касса · эпизодическая выплата' },
              ]}
              onChange={(expensePaymentSource) => {
                const source = expensePaymentSource as ExpensePaymentSource
                const supplier = suppliers.find((item) => item.id === expenseForm.supplierId)
                setExpenseForm({
                  ...expenseForm,
                  expensePaymentSource: source,
                  expenseTypeId: getSupplierAccrualExpenseType(supplier, expenseTypes)?.id ?? '',
                  expenseFundId: supplier?.expenseFundId ?? '',
                  confirmNegativeFundBalance: false,
                })
              }} />
          ))}
          {financeField('expenseSupplier', (
            <SelectControl
              aria-label="Поставщик для выплаты"
              required
              value={expenseForm.supplierId}
              options={suppliers
                .filter((supplier) => Boolean(getSupplierAccrualExpenseType(supplier, expenseTypes) && supplier.expenseFundId))
                .map((supplier) => ({ value: supplier.id, label: supplier.name }))}
              onChange={(supplierId) => {
                const supplier = suppliers.find((item) => item.id === supplierId)
                setExpenseForm({
                  ...expenseForm,
                  supplierId,
                  expenseTypeId: getSupplierAccrualExpenseType(supplier, expenseTypes)?.id ?? '',
                  expenseFundId: supplier?.expenseFundId ?? '',
                  confirmNegativeFundBalance: false,
                })
              }} />
          ))}
          {financeField('expenseType', supplierExpenseServiceSelect)}
          {expenseServiceLoadError ? <FormError>{expenseServiceLoadError}</FormError> : null}
          {financeField('expensePaymentType', (
            <SelectControl
              aria-label="Тип выплаты"
              required
              value={expenseForm.expensePaymentType}
              options={expensePaymentTypeOptions}
              onChange={(expensePaymentType) => setExpenseForm({ ...expenseForm, expensePaymentType: expensePaymentType as ExpensePaymentType })} />
          ))}
          <p className="form-hint">Фонд расходования: <strong>{expenseService?.fundName || 'не настроен'}</strong>. Источник выплаты: <strong>{expenseForm.expensePaymentSource === 'cash' ? 'касса' : 'банковский счёт'}</strong>.</p>
          <div className="inline-fields">
            {financeField('expenseDate', <LocalizedDatePicker ariaLabel="Дата выплаты" mode="date" value={expenseForm.operationDate} onChange={(operationDate) => setExpenseForm({ ...expenseForm, operationDate })} required />)}
            {financeField('expenseMonth', <LocalizedDatePicker ariaLabel="Месяц выплаты" mode="month" value={expenseForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setExpenseForm({ ...expenseForm, accountingMonth: `${accountingMonth}-01` })} required />)}
          </div>
          <div className="inline-fields">
            {financeField('expenseAmount', <MoneyInput aria-label="Сумма выплаты" min="0.01" value={expenseForm.amount} onValueChange={(amount) => setExpenseForm({ ...expenseForm, amount, confirmNegativeFundBalance: false })} required />)}
            {financeField('expenseDocument', <input aria-label="Документ выплаты" placeholder="Номер документа" value={expenseForm.documentNumber} onChange={(event) => setExpenseForm({ ...expenseForm, documentNumber: event.target.value })} />)}
          </div>
          {financeField('expenseComment', <input aria-label="Комментарий выплаты" placeholder="Комментарий платежа" value={expenseForm.comment} onChange={(event) => setExpenseForm({ ...expenseForm, comment: event.target.value })} />)}
          {renderExpenseFundConfirmation()}
          <FormValidationSummary title={getFinanceEditorValidationTitle('expense')} items={expenseValidationErrors} />
        </>
      )
    }

    if (section === 'accruals') {
      const editedAccrual = financeEditor?.mode === 'edit' && financeEditor.record && 'irregularPaymentId' in financeEditor.record
        ? financeEditor.record as AccrualDto
        : null
      const isIrregular = Boolean(editedAccrual?.irregularPaymentId || editedAccrual?.basis)
      return (
        <>
          {financeField('accrualGarage', (
            <SelectControl aria-label="Гараж для начисления" required value={accrualForm.garageId} options={[
              { value: '', label: 'Выберите гараж' },
              ...garages.map((garage) => ({ value: garage.id, label: `Гараж ${garage.number}` })),
            ]} onChange={(garageId) => setAccrualForm({ ...accrualForm, garageId })} />
          ))}
          {financeField('accrualIncomeType', (
            <SelectControl aria-label="Вид начисления" required value={accrualForm.incomeTypeId} options={isIrregular ? [
              { value: accrualForm.incomeTypeId, label: editedAccrual?.irregularPaymentName ?? editedAccrual?.basis ?? 'Разовое начисление' },
            ] : [
              { value: '', label: 'Выберите вид' },
              ...incomeTypes.map((item) => ({ value: item.id, label: item.name })),
            ]} disabled={isIrregular} onChange={(incomeTypeId) => setAccrualForm({ ...accrualForm, incomeTypeId })} />
          ))}
          <div className="inline-fields">
          {financeField('accrualMonth', <LocalizedDatePicker ariaLabel="Месяц начисления" mode="month" value={accrualForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setAccrualForm({ ...accrualForm, accountingMonth: `${accountingMonth}-01` })} required />)}
            {financeField('accrualAmount', <MoneyInput aria-label="Сумма начисления" min="0.01" value={accrualForm.amount} onValueChange={(amount) => setAccrualForm({ ...accrualForm, amount })} required />)}
          </div>
          {financeField('accrualSource', <input aria-label="Источник начисления" value={formatAccrualSource(accrualForm.source)} readOnly />)}
          {financeField('accrualComment', <input aria-label="Комментарий к начислению" placeholder="Комментарий" value={accrualForm.comment} onChange={(event) => setAccrualForm({ ...accrualForm, comment: event.target.value })} />)}
          <FormValidationSummary title={getFinanceEditorValidationTitle('accruals')} items={accrualValidationErrors} />
        </>
      )
    }

    if (section === 'supplierAccruals') {
      return (
        <>
          {financeField('supplierAccrualSupplier', (
            <SelectControl aria-label="Поставщик для начисления" required value={supplierAccrualForm.supplierId} options={[
              { value: '', label: 'Выберите поставщика' },
              ...suppliers.map((supplier) => ({ value: supplier.id, label: supplier.name })),
            ]} onChange={selectSupplierForAccrual} />
          ))}
          {financeField('supplierAccrualType', supplierAccrualServiceSelect)}
          {accrualService?.fundName ? <p className="form-hint">Фонд расходования: {accrualService.fundName}</p> : null}
          {accrualServiceLoadError ? <FormError>{accrualServiceLoadError}</FormError> : null}
          <div className="inline-fields">
          {financeField('supplierAccrualMonth', <LocalizedDatePicker ariaLabel="Месяц начисления поставщику" mode="month" value={supplierAccrualForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setSupplierAccrualForm({ ...supplierAccrualForm, accountingMonth: `${accountingMonth}-01` })} required />)}
            {financeField('supplierAccrualAmount', <MoneyInput aria-label="Сумма начисления поставщику" min="0.01" value={supplierAccrualForm.amount} onValueChange={(amount) => setSupplierAccrualForm({ ...supplierAccrualForm, amount })} required />)}
          </div>
          {financeField('supplierAccrualSource', <input aria-label="Источник начисления поставщику" value={formatAccrualSource(supplierAccrualForm.source)} readOnly />)}
          <div className="inline-fields">
            {financeField('supplierAccrualDocument', <input aria-label="Документ начисления поставщику" placeholder="Номер документа" value={supplierAccrualForm.documentNumber} onChange={(event) => setSupplierAccrualForm({ ...supplierAccrualForm, documentNumber: event.target.value })} />)}
            {financeField('supplierAccrualComment', <input aria-label="Комментарий начисления поставщику" placeholder="Комментарий" value={supplierAccrualForm.comment} onChange={(event) => setSupplierAccrualForm({ ...supplierAccrualForm, comment: event.target.value })} />)}
          </div>
          <FormValidationSummary title={getFinanceEditorValidationTitle('supplierAccruals')} items={supplierAccrualValidationErrors} />
        </>
      )
    }

    if (section === 'supplierGroupSalaryAccruals') {
      return (
        <>
          {financeField('salaryGroup', (
            <SelectControl aria-label="Группа для зарплаты" required disabled={saving === 'salary-accruals'} value={salaryForm.supplierGroupId} options={[
              { value: '', label: 'Выберите группу' },
              ...supplierGroups.map((group) => ({ value: group.id, label: group.name })),
            ]} onChange={(supplierGroupId) => setSalaryForm({ ...salaryForm, supplierGroupId })} />
          ))}
          <div className="inline-fields">
          {financeField('salaryMonth', <LocalizedDatePicker ariaLabel="Месяц зарплаты" disabled={saving === 'salary-accruals'} mode="month" value={salaryForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setSalaryForm({ ...salaryForm, accountingMonth: `${accountingMonth}-01` })} required />)}
            {financeField('salaryAmount', <MoneyInput aria-label="Сумма зарплаты" disabled={saving === 'salary-accruals'} min="0.01" value={salaryForm.amount} onValueChange={(amount) => setSalaryForm({ ...salaryForm, amount })} required />)}
          </div>
          <div className="inline-fields">
            {financeField('salaryDocument', <input aria-label="Документ зарплаты" disabled={saving === 'salary-accruals'} placeholder="Номер документа" value={salaryForm.documentNumber} onChange={(event) => setSalaryForm({ ...salaryForm, documentNumber: event.target.value })} />)}
            {financeField('salaryComment', <input aria-label="Комментарий зарплаты" disabled={saving === 'salary-accruals'} placeholder="Комментарий" value={salaryForm.comment} onChange={(event) => setSalaryForm({ ...salaryForm, comment: event.target.value })} />)}
          </div>
          <FormValidationSummary title={getFinanceEditorValidationTitle('supplierGroupSalaryAccruals')} items={salaryValidationErrors} />
          {salaryStatus ? <p className="form-hint">{salaryStatus}</p> : null}
        </>
      )
    }

    return (
      <>
        {financeField('meterGarage', (
          <SelectControl aria-label="Гараж для показания" required value={meterForm.garageId} options={[
            { value: '', label: 'Выберите гараж' },
            ...garages.map((garage) => ({ value: garage.id, label: `Гараж ${garage.number}` })),
          ]} onChange={(garageId) => setMeterForm({ ...meterForm, garageId })} />
        ))}
        {financeField('meterKind', (
          <SelectControl aria-label="Тип счетчика" required value={meterForm.meterKind} options={[
            { value: 'water', label: 'Вода' },
            { value: 'electricity', label: 'Электричество' },
          ]} onChange={(meterKind) => setMeterForm({ ...meterForm, meterKind })} />
        ))}
        <div className="inline-fields">
          {financeField('meterMonth', <LocalizedDatePicker ariaLabel="Месяц показания" mode="month" value={meterForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setMeterForm({ ...meterForm, accountingMonth: `${accountingMonth}-01` })} required />)}
          {financeField('meterDate', <LocalizedDatePicker ariaLabel="Дата показания" mode="date" value={meterForm.readingDate} onChange={(readingDate) => setMeterForm({ ...meterForm, readingDate })} required />)}
        </div>
        <div className="inline-fields">
          {financeField('meterCurrentValue', <input aria-label="Текущее показание" type="number" min="0" step="0.001" value={meterForm.currentValue} onChange={(event) => setMeterForm({ ...meterForm, currentValue: Number(event.target.value) })} required />)}
          {financeField('meterComment', <input aria-label="Комментарий к показанию" placeholder="Комментарий" value={meterForm.comment} onChange={(event) => setMeterForm({ ...meterForm, comment: event.target.value })} />)}
        </div>
        <FormValidationSummary title={getFinanceEditorValidationTitle('meterReadings')} items={meterValidationErrors} />
      </>
    )
  }

  const financeEditorHasUnsavedChanges = hasUnsavedFinanceEditorChanges()
  const paymentsHeadingStatus = paymentsPrototypeLoading || !paymentDisplaySettingsLoaded
    ? getFinancePanelLabel('loading')
    : showAllGarageOperations && !financePeriodError
      ? formatCount(summary.operationCount, 'операция', 'операции', 'операций')
      : null

  return (
    <section className={showAllGarageOperations ? 'finance-panel finance-panel--show-overview' : 'finance-panel'} aria-label={getFinancePanelLabel('section')}>
      <PaymentsPrototypePanel
        auth={auth}
        canWritePayments={canWritePayments}
        accrualReasonDisplayMode={accrualReasonDisplayMode}
        payoutEditEnabled={payoutEditEnabled}
        payoutDeleteEnabled={payoutDeleteEnabled}
        dictionaryClient={dictionaryClient}
        expenseTypes={expenseTypes}
        fundsClient={fundsClient}
        financeClient={financeClient}
        garages={garages}
        incomeTypes={incomeTypes}
        irregularPayments={irregularPayments}
        loading={paymentsPrototypeLoading || !paymentDisplaySettingsLoaded}
        suppliers={suppliers}
        staffMembers={staffMembers}
        headingStatus={paymentsHeadingStatus}
        headingNotices={(
          <>
            {error ? (
              <AsyncErrorState
                message={error}
                onRetry={() => setFinanceReloadRevision((value) => value + 1)}
                retrying={referencesLoading || workbenchLoading}
              />
            ) : null}
            {paymentDisplaySettingsError ? <FormError>{paymentDisplaySettingsError}</FormError> : null}
            {!canWritePayments ? <p className="form-hint">{getFinancePanelLabel('readOnlyHint')}</p> : null}
          </>
        )}
        onEnsureReferences={ensureFinanceReferenceBundle}
        onOpenDialog={openPaymentsPrototypeDialog}
        onEditGarageAccrual={(record) => { void openFinanceEditor('accruals', record) }}
        onCancelGarageAccrual={(record) => openCancelFinanceDialog('accruals', record)}
        refreshRevision={paymentsPrototypeRefreshRevision}
        initialTarget={initialTarget}
        paymentDisplaySettingsLoaded={paymentDisplaySettingsLoaded}
        showGarageDebtPeriodByDefault={showGarageDebtPeriodByDefault}
      />

      {!financePeriodError ? <div className="summary-strip" aria-label={getFinancePanelLabel('summary')}>
        {[
          [getFinancePanelLabel('incomeTotal'), formatMoney(summary.incomeTotal)],
          [getFinancePanelLabel('accrualTotal'), formatMoney(summary.accrualTotal)],
          [formatDebtLabel(summary.debt), formatDebtAmount(summary.debt), getDebtClassName(summary.debt)],
          [getFinancePanelLabel('expenseTotal'), formatMoney(summary.expenseTotal)],
          [getFinancePanelLabel('balance'), formatMoney(summary.balance)],
          [getFinancePanelLabel('meterReadings'), summary.meterReadingCount],
        ].map(([label, value, className]) => (
          <div key={label}><span>{label}</span><strong className={className as string | undefined}>{value}</strong></div>
        ))}
      </div> : null}

      {advancedFinanceToolsVisible ? <div className="finance-toolbar-actions">
        <button className="secondary-button" type="button" aria-expanded={journalOpen} onClick={() => setJournalOpen((value) => !value)}>
          <History size={16} aria-hidden="true" />
          <span>{journalOpen ? 'Скрыть единый журнал' : 'Единый журнал операций'}</span>
        </button>
        {canWritePayments ? <button className="secondary-button" type="button" onClick={() => void openRecalculation()}><RotateCcw size={16} aria-hidden="true" /><span>Перерасчёт начислений</span></button> : null}
      </div> : null}
      {advancedFinanceToolsVisible && journalOpen ? (
        <Suspense fallback={<TableLoadingState label="Загружаем единый журнал" />}>
          <FinancialJournalPanel
            auth={auth}
            financeClient={financeClient}
            fundsClient={fundsClient}
            onEdit={editJournalEntry}
            onOpenAudit={onOpenAudit}
          />
        </Suspense>
      ) : null}

      {advancedFinanceToolsVisible && recalculationOpen ? (
        <div className="modal-backdrop" role="presentation">
          <section ref={recalculationDialogRef} className="detail-dialog detail-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="regular-recalculation-title">
            <div className="detail-dialog-header">
              <div><p className="eyebrow">Безопасная операция</p><h3 id="regular-recalculation-title">Перерасчёт начислений</h3><p>Внесённые оплаты сохраняются и распределяются заново: разница становится долгом или переплатой. Исторические суммы без исходной формулы не изменяются. Перед применением система повторно проверит, что исходные данные не менялись.</p></div>
              <button ref={recalculationCloseRef} className="icon-button" type="button" aria-label="Закрыть перерасчёт начислений" disabled={recalculationPending} onClick={() => setRecalculationOpen(false)}><X size={18} aria-hidden="true" /></button>
            </div>
            <div className="inline-fields">
              <SelectControl aria-label="Вид начисления для перерасчёта" required value={recalculationForm.incomeTypeId} options={[{ value: '', label: 'Выберите вид начисления' }, ...incomeTypes.map((item) => ({ value: item.id, label: item.name }))]} disabled={recalculationPending} onChange={(incomeTypeId) => { setRecalculationForm((current) => ({ ...current, incomeTypeId })); setRecalculationPreview(null) }} />
              <SelectControl aria-label="Тариф для перерасчёта" required value={recalculationForm.tariffId} options={[{ value: '', label: 'Выберите тариф' }, ...recalculationTariffs.map((item) => ({ value: item.id, label: item.name }))]} disabled={recalculationPending} onChange={(tariffId) => { setRecalculationForm((current) => ({ ...current, tariffId })); setRecalculationPreview(null) }} />
              <LocalizedDatePicker ariaLabel="Месяц перерасчёта" mode="month" value={recalculationForm.accountingMonth} required disabled={recalculationPending} onChange={(accountingMonth) => { setRecalculationForm((current) => ({ ...current, accountingMonth })); setRecalculationPreview(null) }} />
            </div>
            <button className="secondary-button" type="button" disabled={recalculationPending} onClick={() => void previewRecalculation()}>{recalculationPending ? 'Проверяем…' : 'Показать затронутые строки'}</button>
            {recalculationError ? <FormError>{recalculationError}</FormError> : null}
            {recalculationPreview ? (
              <section aria-label="Отчёт предпросмотра перерасчёта">
                <div className="summary-strip">
                  <div><span>Изменятся</span><strong>{recalculationPreview.changeCount}</strong></div>
                  <div><span>Только снимок</span><strong>{recalculationPreview.snapshotOnlyCount}</strong></div>
                  <div><span>Оплачены и защищены</span><strong>{recalculationPreview.protectedPaidCount}</strong></div>
                  <div><span>Было</span><strong>{formatMoney(recalculationPreview.currentTotal)}</strong></div>
                  <div><span>Станет</span><strong>{formatMoney(recalculationPreview.proposedTotal)}</strong></div>
                </div>
                <div className="dictionary-table-scroll"><table className="dictionary-table" aria-label="Строки безопасного перерасчёта"><thead><tr><th>Гараж</th><th>Было</th><th>Станет</th><th>Действие</th><th>Пояснение</th></tr></thead><tbody>{recalculationPreview.rows.map((row) => <tr key={row.accrualId}><td>{row.garageNumber}</td><td>{formatMoney(row.currentAmount)}</td><td>{row.proposedAmount === null ? '—' : formatMoney(row.proposedAmount)}</td><td>{regularAccrualRecalculationActionLabels[row.action]}</td><td>{row.explanation}</td></tr>)}</tbody></table></div>
                {!recalculationPreview.applied ? <FormField label="Основание перерасчёта"><textarea aria-label="Основание перерасчёта начислений" required={actionCommentsRequired} value={recalculationForm.reason} onChange={(event) => setRecalculationForm((current) => ({ ...current, reason: event.target.value }))} /></FormField> : <StatusMessage>Перерасчёт применён. Оплаченные строки сохранены без изменений.</StatusMessage>}
              </section>
            ) : null}
            <div className="detail-dialog-actions">
              <button className="ghost-button" type="button" disabled={recalculationPending} onClick={() => setRecalculationOpen(false)}>Закрыть</button>
              {recalculationPreview && !recalculationPreview.applied ? <button className="primary-button" type="button" disabled={recalculationPending || recalculationPreview.errorCount > 0} onClick={() => void applyRecalculation()}>{recalculationPending ? 'Применяем…' : 'Применить проверенный перерасчёт'}</button> : null}
            </div>
          </section>
        </div>
      ) : null}

      <div className="finance-workbench">
        <div className="finance-tabs" role="tablist" aria-label={getFinanceToolbarLabel('sectionTabs')}>
          {financeSectionOptions.map((section) => (
            <button
              type="button"
              role="tab"
              aria-selected={activeFinanceSection === section.key}
              className={activeFinanceSection === section.key ? 'is-active' : undefined}
              key={section.key}
              onClick={() => selectFinanceSection(section.key)}
            >
              <span>{section.label}</span>
              {!financePeriodError ? <small>{getFinanceSectionDescription(section, financeSectionCounts)}</small> : null}
            </button>
          ))}
        </div>

        <div className="dictionary-toolbar finance-table-toolbar">
          <div className="finance-period-filter" aria-label={getFinanceToolbarLabel('periodFilter')}>
            <LocalizedDatePicker ariaLabel={getFinanceToolbarLabel('periodFrom')} mode="month" aria-invalid={Boolean(financePeriodError)} aria-describedby={financePeriodError ? financePeriodErrorId : undefined} value={financeFilter.monthFrom} onChange={(monthFrom) => setFinanceFilter((current) => ({ ...current, monthFrom }))} />
            <LocalizedDatePicker ariaLabel={getFinanceToolbarLabel('periodTo')} mode="month" aria-invalid={Boolean(financePeriodError)} aria-describedby={financePeriodError ? financePeriodErrorId : undefined} value={financeFilter.monthTo} onChange={(monthTo) => setFinanceFilter((current) => ({ ...current, monthTo }))} />
          </div>
          <label className="dictionary-search">
            <Search size={16} aria-hidden="true" />
            <input aria-label={getFinanceToolbarLabel('search')} placeholder={getFinanceToolbarLabel('searchPlaceholder')} value={financeSearchInput} onChange={(event) => setFinanceSearchInput(event.target.value)} />
          </label>
          {activeFinanceSection === 'accruals' ? <label className="dictionary-archive-toggle"><input type="checkbox" aria-label="Показывать отмененные начисления" checked={financeFilter.includeCanceled} onChange={(event) => setFinanceFilter((current) => ({ ...current, includeCanceled: event.target.checked }))} /><span>Показывать отмененные</span></label> : null}
          <div className="finance-toolbar-actions">
            {activeFinanceSection === 'supplierAccruals' ? (
              <button className="ghost-button" type="button" disabled={!canWritePayments} onClick={() => void openFinanceEditor('supplierGroupSalaryAccruals')}>
                <span>{getFinanceToolbarLabel('supplierGroupSalaryAccruals')}</span>
              </button>
            ) : null}
          </div>
        </div>

        {financePeriodError ? <FormError id={financePeriodErrorId}>{financePeriodError}</FormError> : <div className="dictionary-table-shell">
          <div
            className={`dictionary-table-scroll${loading && getActiveFinanceRowsCount() === 0 ? ' dictionary-table-scroll--loading' : ''}`}
            role="group"
            aria-label={getFinanceToolbarLabel('tableArea')}
            aria-busy={loading}
            tabIndex={getActiveFinanceRowsCount() === 0 ? 0 : -1}
            onContextMenu={(event) => openFinanceContextMenu(event, activeFinanceSection)}
            onKeyDown={handleFinanceTableAreaKeyDown}
          >
            {renderFinanceTable()}
            {loading && getActiveFinanceRowsCount() === 0 ? <TableLoadingState label="Загружаем таблицу платежей" /> : null}
            {loading && getActiveFinanceRowsCount() > 0 ? <BackgroundRefreshStatus label="Обновляем таблицу платежей" /> : null}
            {!loading && getActiveFinanceRowsCount() === 0 ? <StatusMessage>{getFinanceToolbarLabel('emptyState')}</StatusMessage> : null}
          </div>
          <TablePagination
            ariaLabel={getFinanceToolbarLabel('pagination')}
            totalCount={financePage.totalCount}
            offset={financePage.offset}
            limit={financePage.limit}
            visibleCount={getActiveFinanceRowsCount()}
            disabled={loading}
            pageSizeLabel={getFinanceToolbarLabel('pageSize')}
            onPageChange={(page) => void loadFinanceWorkbench(activeFinanceSection, (page - 1) * financePage.limit, financePage.limit)}
            onPageSizeChange={(limit) => void loadFinanceWorkbench(activeFinanceSection, 0, limit)}
          />
        </div>}
      </div>

      <div className="finance-grid">
        <form className="dictionary-form" onSubmit={saveIncome}>
          <h3>Новое поступление</h3>
          <div className="inline-fields">
            <label className="dictionary-search">
              <Search size={16} aria-hidden="true" />
              <input aria-label={getFinanceToolbarLabel('incomeGarageSearch')} placeholder={getFinanceToolbarLabel('incomeGarageSearchPlaceholder')} value={incomeGarageSearch} onChange={(event) => setIncomeGarageSearch(event.target.value)} />
            </label>
            <button className="icon-button" type="button" aria-label={getFinanceToolbarLabel('incomeGarageSearchSubmit')} disabled={saving === 'income-garage-search'} onClick={() => void searchIncomeGarages()}>
              <Search size={16} aria-hidden="true" />
            </button>
          </div>
          {incomeGarageSearchStatus ? <p className="form-hint" role="status" aria-live="polite">{incomeGarageSearchStatus}</p> : null}
          <SelectControl aria-label="Гараж для поступления" value={incomeForm.garageId} options={[
            { value: '', label: 'Выберите гараж' },
            ...incomeGarageOptions.map((garage) => ({ value: garage.id, label: garage.ownerName ? `Гараж ${garage.number} - ${garage.ownerName}` : `Гараж ${garage.number}` })),
          ]} onChange={(garageId) => setIncomeForm({ ...incomeForm, garageId })} />
          <SelectControl aria-label="Вид поступления для платежа" value={incomeForm.incomeTypeId} options={[
            { value: '', label: 'Выберите вид' },
            ...incomeTypes.map((item) => ({ value: item.id, label: item.name })),
          ]} onChange={(incomeTypeId) => setIncomeForm({ ...incomeForm, incomeTypeId })} />
          <div className="inline-fields">
            <LocalizedDatePicker ariaLabel="Дата поступления" mode="date" value={incomeForm.operationDate} onChange={(operationDate) => setIncomeForm({ ...incomeForm, operationDate })} required />
            <LocalizedDatePicker ariaLabel="Месяц поступления" mode="month" value={incomeForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setIncomeForm({ ...incomeForm, accountingMonth: `${accountingMonth}-01` })} required />
          </div>
          <div className="inline-fields">
            <MoneyInput aria-label="Сумма поступления" min="0.01" value={incomeForm.amount} onValueChange={(amount) => setIncomeForm({ ...incomeForm, amount })} required />
            <input aria-label="Документ поступления" placeholder="Документ" value={incomeForm.documentNumber} onChange={(event) => setIncomeForm({ ...incomeForm, documentNumber: event.target.value })} />
          </div>
          <input aria-label="Комментарий поступления" placeholder="Комментарий платежа" value={incomeForm.comment} onChange={(event) => setIncomeForm({ ...incomeForm, comment: event.target.value })} />
          <FormValidationSummary title={getFinanceEditorValidationTitle('income')} items={incomeValidationErrors} />
          <button className="secondary-button" type="submit" disabled={!canWritePayments || saving === 'income' || !incomeForm.garageId || !incomeForm.incomeTypeId}>
            <span>Провести</span>
          </button>
        </form>

        <form className="dictionary-form" onSubmit={saveExpense}>
          <h3>Новая выплата</h3>
          <SelectControl
            aria-label="Источник выплаты"
            value={expenseForm.expensePaymentSource}
            options={[
              { value: 'bank', label: 'Банк · регулярный поставщик' },
              { value: 'cash', label: 'Касса · эпизодическая выплата' },
            ]}
            onChange={(expensePaymentSource) => {
              const source = expensePaymentSource as ExpensePaymentSource
              const supplier = suppliers.find((item) => item.id === expenseForm.supplierId)
              setExpenseForm({
                ...expenseForm,
                expensePaymentSource: source,
                expenseTypeId: getSupplierAccrualExpenseType(supplier, expenseTypes)?.id ?? '',
                expenseFundId: supplier?.expenseFundId ?? '',
                  confirmNegativeFundBalance: false,
              })
            }} />
          <SelectControl
            aria-label="Поставщик для выплаты"
            value={expenseForm.supplierId}
            options={suppliers
              .filter((supplier) => Boolean(getSupplierAccrualExpenseType(supplier, expenseTypes) && supplier.expenseFundId))
              .map((supplier) => ({ value: supplier.id, label: supplier.name }))}
            onChange={(supplierId) => {
              const supplier = suppliers.find((item) => item.id === supplierId)
              setExpenseForm({
                ...expenseForm,
                supplierId,
                expenseTypeId: getSupplierAccrualExpenseType(supplier, expenseTypes)?.id ?? '',
                expenseFundId: supplier?.expenseFundId ?? '',
                  confirmNegativeFundBalance: false,
              })
            }} />
          {supplierExpenseServiceSelect}
          {expenseServiceLoadError ? <FormError>{expenseServiceLoadError}</FormError> : null}
          <SelectControl
            aria-label="Тип выплаты"
            value={expenseForm.expensePaymentType}
            options={expensePaymentTypeOptions}
            onChange={(expensePaymentType) => setExpenseForm({ ...expenseForm, expensePaymentType: expensePaymentType as ExpensePaymentType })} />
          <p className="form-hint">Фонд расходования: <strong>{expenseService?.fundName || 'не настроен'}</strong>. Источник выплаты: <strong>{expenseForm.expensePaymentSource === 'cash' ? 'касса' : 'банковский счёт'}</strong>.</p>
          <div className="inline-fields">
            <LocalizedDatePicker ariaLabel="Дата выплаты" mode="date" value={expenseForm.operationDate} onChange={(operationDate) => setExpenseForm({ ...expenseForm, operationDate })} required />
            <LocalizedDatePicker ariaLabel="Месяц выплаты" mode="month" value={expenseForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setExpenseForm({ ...expenseForm, accountingMonth: `${accountingMonth}-01` })} required />
          </div>
          <div className="inline-fields">
            <MoneyInput aria-label="Сумма выплаты" min="0.01" value={expenseForm.amount} onValueChange={(amount) => setExpenseForm({ ...expenseForm, amount, confirmNegativeFundBalance: false })} required />
            <input aria-label="Документ выплаты" placeholder="Документ" value={expenseForm.documentNumber} onChange={(event) => setExpenseForm({ ...expenseForm, documentNumber: event.target.value })} />
          </div>
          <input aria-label="Комментарий выплаты" placeholder="Комментарий платежа" value={expenseForm.comment} onChange={(event) => setExpenseForm({ ...expenseForm, comment: event.target.value })} />
          {renderExpenseFundConfirmation()}
          <FormValidationSummary title={getFinanceEditorValidationTitle('expense')} items={expenseValidationErrors} />
          <button className="secondary-button" type="submit" disabled={!canWritePayments || saving === 'expense' || !expenseForm.supplierId || !expenseForm.expenseTypeId}>
            <span>Провести</span>
          </button>
        </form>

        <form className="dictionary-form" onSubmit={saveAccrual}>
          <h3>Ручное начисление</h3>
          <SelectControl aria-label="Гараж для начисления" value={accrualForm.garageId} options={[
            { value: '', label: 'Выберите гараж' },
            ...garages.map((garage) => ({ value: garage.id, label: `Гараж ${garage.number}` })),
          ]} onChange={(garageId) => setAccrualForm({ ...accrualForm, garageId })} />
          <SelectControl aria-label="Вид начисления" value={accrualForm.incomeTypeId} options={[
            { value: '', label: 'Выберите вид' },
            ...incomeTypes.map((item) => ({ value: item.id, label: item.name })),
          ]} onChange={(incomeTypeId) => setAccrualForm({ ...accrualForm, incomeTypeId })} />
          <div className="inline-fields">
          <LocalizedDatePicker ariaLabel="Месяц начисления" mode="month" value={accrualForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setAccrualForm({ ...accrualForm, accountingMonth: `${accountingMonth}-01` })} required />
            <MoneyInput aria-label="Сумма начисления" min="0.01" value={accrualForm.amount} onValueChange={(amount) => setAccrualForm({ ...accrualForm, amount })} required />
          </div>
          <input aria-label="Комментарий начисления" placeholder="Комментарий (необязательно)" value={accrualForm.comment} onChange={(event) => setAccrualForm({ ...accrualForm, comment: event.target.value })} />
          <FormValidationSummary title={getFinanceEditorValidationTitle('accruals')} items={accrualValidationErrors} />
          <button className="secondary-button" type="submit" disabled={!canWritePayments || saving === 'accrual' || !accrualForm.garageId || !accrualForm.incomeTypeId}>
            <span>Начислить</span>
          </button>
        </form>

        <form className="dictionary-form" onSubmit={saveSupplierAccrual}>
          <h3>Начисление поставщику</h3>
          <SelectControl aria-label="Поставщик для начисления" value={supplierAccrualForm.supplierId} options={[
            { value: '', label: 'Выберите поставщика' },
            ...suppliers.map((supplier) => ({ value: supplier.id, label: supplier.name })),
          ]} onChange={selectSupplierForAccrual} />
          {supplierAccrualServiceSelect}
          {accrualService?.fundName ? <p className="form-hint">Фонд расходования: {accrualService.fundName}</p> : null}
          {accrualServiceLoadError ? <FormError>{accrualServiceLoadError}</FormError> : null}
          <div className="inline-fields">
          <LocalizedDatePicker ariaLabel="Месяц начисления поставщику" mode="month" value={supplierAccrualForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setSupplierAccrualForm({ ...supplierAccrualForm, accountingMonth: `${accountingMonth}-01` })} required />
            <MoneyInput aria-label="Сумма начисления поставщику" min="0.01" value={supplierAccrualForm.amount} onValueChange={(amount) => setSupplierAccrualForm({ ...supplierAccrualForm, amount })} required />
          </div>
          <div className="inline-fields">
            <input aria-label="Документ начисления поставщику" placeholder="Документ" value={supplierAccrualForm.documentNumber} onChange={(event) => setSupplierAccrualForm({ ...supplierAccrualForm, documentNumber: event.target.value })} />
            <input aria-label="Комментарий начисления поставщику" placeholder="Комментарий (необязательно)" value={supplierAccrualForm.comment} onChange={(event) => setSupplierAccrualForm({ ...supplierAccrualForm, comment: event.target.value })} />
          </div>
          <FormValidationSummary title={getFinanceEditorValidationTitle('supplierAccruals')} items={supplierAccrualValidationErrors} />
          <button className="secondary-button" type="submit" disabled={!canWritePayments || saving === 'supplier-accrual' || !supplierAccrualForm.supplierId || !supplierAccrualForm.expenseTypeId}>
            <span>Начислить</span>
          </button>
        </form>

        <form className="dictionary-form" onSubmit={saveMeterReading}>
          <h3>Показание счетчика</h3>
          <SelectControl aria-label="Гараж для счетчика" value={meterForm.garageId} options={[
            { value: '', label: 'Выберите гараж' },
            ...garages.map((garage) => ({ value: garage.id, label: `Гараж ${garage.number}` })),
          ]} onChange={(garageId) => setMeterForm({ ...meterForm, garageId })} />
          <SelectControl aria-label="Тип счетчика" value={meterForm.meterKind} options={[
            { value: 'water', label: 'Вода' },
            { value: 'electricity', label: 'Электричество' },
          ]} onChange={(meterKind) => setMeterForm({ ...meterForm, meterKind })} />
          <div className="inline-fields">
            <LocalizedDatePicker ariaLabel="Месяц показания" mode="month" value={meterForm.accountingMonth.slice(0, 7)} onChange={(accountingMonth) => setMeterForm({ ...meterForm, accountingMonth: `${accountingMonth}-01` })} required />
            <LocalizedDatePicker ariaLabel="Дата показания" mode="date" value={meterForm.readingDate} onChange={(readingDate) => setMeterForm({ ...meterForm, readingDate })} required />
          </div>
          <div className="inline-fields">
            <input aria-label="Новое показание" type="number" min="0" step="0.001" value={meterForm.currentValue} onChange={(event) => setMeterForm({ ...meterForm, currentValue: Number(event.target.value) })} required />
            <input aria-label="Комментарий счетчика" placeholder="Комментарий" value={meterForm.comment} onChange={(event) => setMeterForm({ ...meterForm, comment: event.target.value })} />
          </div>
          <FormValidationSummary title={getFinanceEditorValidationTitle('meterReadings', 'detailed')} items={meterValidationErrors} />
          <button className="secondary-button" type="submit" disabled={!canWritePayments || saving === 'meter-reading' || !meterForm.garageId}>
            <span>Внести</span>
          </button>
        </form>

        {financePreviewsError ? <FormError>Не удалось загрузить часть последних операций. Основная таблица платежей продолжает работать.</FormError> : null}

        <div className="operation-list" role="table" aria-label={getFinanceVisibleListTableLabel('operations')} aria-busy={financePreviewPending.operations}>
          <div className="operation-row header" role="row">
            {getFinanceVisibleListTableHeaders('operations').map((header) => <span role="columnheader" key={header}>{header}</span>)}
          </div>
          {financePreviewPending.operations && operations.length === 0 ? <TableLoadingState label="Загружаем последние операции" rows={2} columns={3} /> : null}
          {financePreviewPending.operations && operations.length > 0 ? <BackgroundRefreshStatus label="Обновляем последние операции" /> : null}
          {!financePreviewPending.operations && !financePreviewFailures.operations && operations.length === 0 ? <StatusMessage>{getFinanceVisibleListEmptyLabel('operations')}</StatusMessage> : null}
          {operations.length > 0 ? visibleOperations.map((operation) => (
            <div className="operation-row" role="row" key={operation.id}>
              <span role="cell">{formatDateOnly(operation.operationDate)}</span>
              <span role="cell">
                <strong>{operation.operationKind === 'income' ? operation.incomeTypeName : operation.expenseTypeName}</strong>
                <small>{operation.operationKind === 'income' ? `Гараж ${operation.garageNumber}` : operation.supplierName ?? operation.counterpartyName ?? 'Получатель не указан'}</small>
                {operation.operationKind === 'income' && operation.garageDebtBefore !== null && operation.garageDebtAfter !== null ? (
                  <small className="balance-history">Долг: {formatMoney(operation.garageDebtBefore)} → {formatMoney(operation.garageDebtAfter)}</small>
                ) : null}
                {operation.operationKind === 'expense' && operation.supplierDebtBefore !== null && operation.supplierDebtAfter !== null ? (
                  <small className="balance-history">Обязательство: {formatMoney(operation.supplierDebtBefore)} → {formatMoney(operation.supplierDebtAfter)}</small>
                ) : null}
                {operation.paymentAllocations.length > 0 ? (
                  <small className="balance-history">Разбивка: {formatPaymentAllocations(operation.paymentAllocations)}</small>
                ) : null}
              </span>
              <span role="cell" className={`operation-amount ${operation.operationKind === 'income' ? 'money-income' : 'money-expense'}`}>
                {operation.operationKind === 'income' ? '+' : '-'}
                {formatMoney(operation.amount)}
              </span>
            </div>
          )) : null}
          {operations.length > 0 && operationPreviewTotal > visibleOperations.length ? <StatusMessage>{formatFinanceVisibleListStatus(visibleOperations.length, operationPreviewTotal, 'operations')}</StatusMessage> : null}
        </div>

        <div className="operation-list" role="table" aria-label={getFinanceVisibleListTableLabel('accruals')} aria-busy={financePreviewPending.accruals}>
          <div className="operation-row header" role="row">
            {getFinanceVisibleListTableHeaders('accruals').map((header) => <span role="columnheader" key={header}>{header}</span>)}
          </div>
          {financePreviewPending.accruals && accruals.length === 0 ? <TableLoadingState label="Загружаем последние начисления" rows={2} columns={3} /> : null}
          {financePreviewPending.accruals && accruals.length > 0 ? <BackgroundRefreshStatus label="Обновляем последние начисления" /> : null}
          {!financePreviewPending.accruals && !financePreviewFailures.accruals && accruals.length === 0 ? <StatusMessage>{getFinanceVisibleListEmptyLabel('accruals')}</StatusMessage> : null}
          {accruals.length > 0 ? visibleAccruals.map((accrual) => (
            <div
              className="operation-row operation-row--interactive"
              role="row"
              tabIndex={0}
              aria-label={`Разбивка начисления ${accrual.basis ?? accrual.incomeTypeName} гараж ${accrual.garageNumber}`}
              key={accrual.id}
              onDoubleClick={() => openAccrualBreakdown({ kind: 'garage', accrual })}
              onKeyDown={(event) => handleAccrualBreakdownKeyDown(event, { kind: 'garage', accrual })}
            >
              <span role="cell">{formatMonth(accrual.accountingMonth)}</span>
              <span role="cell">
                <strong>{accrual.basis ?? accrual.incomeTypeName}</strong>
                <small>Гараж {accrual.garageNumber}</small>
                {accrual.accountingYear ? <small>Учетный год: {accrual.accountingYear}</small> : null}
                <small>{formatAccrualSource(accrual.source)}</small>
              </span>
              <span role="cell" className="operation-amount money-accrual">
                {formatMoney(accrual.amount)}
              </span>
            </div>
          )) : null}
          {accruals.length > 0 && summary.accrualCount > visibleAccruals.length ? <StatusMessage>{formatFinanceVisibleListStatus(visibleAccruals.length, summary.accrualCount, 'accruals')}</StatusMessage> : null}
        </div>

        <div className="operation-list" role="table" aria-label={getFinanceVisibleListTableLabel('supplierAccruals')} aria-busy={financePreviewPending.supplierAccruals}>
          <div className="operation-row header" role="row">
            {getFinanceVisibleListTableHeaders('supplierAccruals').map((header) => <span role="columnheader" key={header}>{header}</span>)}
          </div>
          {financePreviewPending.supplierAccruals && supplierAccruals.length === 0 ? <TableLoadingState label="Загружаем последние начисления поставщикам" rows={2} columns={3} /> : null}
          {financePreviewPending.supplierAccruals && supplierAccruals.length > 0 ? <BackgroundRefreshStatus label="Обновляем последние начисления поставщикам" /> : null}
          {!financePreviewPending.supplierAccruals && !financePreviewFailures.supplierAccruals && supplierAccruals.length === 0 ? <StatusMessage>{getFinanceVisibleListEmptyLabel('supplierAccruals')}</StatusMessage> : null}
          {supplierAccruals.length > 0 ? visibleSupplierAccruals.map((accrual) => (
            <div
              className="operation-row operation-row--interactive"
              role="row"
              tabIndex={0}
              aria-label={`Разбивка начисления поставщику ${accrual.supplierName}`}
              key={accrual.id}
              onDoubleClick={() => openAccrualBreakdown({ kind: 'supplier', accrual })}
              onKeyDown={(event) => handleAccrualBreakdownKeyDown(event, { kind: 'supplier', accrual })}
            >
              <span role="cell">{formatMonth(accrual.accountingMonth)}</span>
              <span role="cell">
                <strong>{accrual.supplierName}</strong>
                <small>{accrual.expenseTypeName}</small>
                <small>{formatAccrualSource(accrual.source)}</small>
              </span>
              <span role="cell" className="operation-amount money-expense">
                {formatMoney(accrual.amount)}
              </span>
            </div>
          )) : null}
          {supplierAccruals.length > 0 && supplierAccrualPreviewTotal > visibleSupplierAccruals.length ? <StatusMessage>{formatFinanceVisibleListStatus(visibleSupplierAccruals.length, supplierAccrualPreviewTotal, 'supplierAccruals')}</StatusMessage> : null}
        </div>

        <div className="operation-list" role="table" aria-label={getFinanceVisibleListTableLabel('meterReadings')} aria-busy={financePreviewPending.meterReadings}>
          <div className="operation-row header" role="row">
            {getFinanceVisibleListTableHeaders('meterReadings').map((header) => <span role="columnheader" key={header}>{header}</span>)}
          </div>
          {financePreviewPending.meterReadings && meterReadings.length === 0 ? <TableLoadingState label="Загружаем последние показания" rows={2} columns={3} /> : null}
          {financePreviewPending.meterReadings && meterReadings.length > 0 ? <BackgroundRefreshStatus label="Обновляем последние показания" /> : null}
          {!financePreviewPending.meterReadings && !financePreviewFailures.meterReadings && meterReadings.length === 0 ? <StatusMessage>{getFinanceVisibleListEmptyLabel('meterReadings')}</StatusMessage> : null}
          {meterReadings.length > 0 ? visibleMeterReadings.map((reading) => (
            <div className="operation-row" role="row" key={reading.id}>
              <span role="cell">{formatMonth(reading.accountingMonth)}</span>
              <span role="cell">
                <strong>{getFinanceMeterKindLabel(reading.meterKind)}</strong>
                <small>
                  Гараж {reading.garageNumber}: {reading.previousValue} → {reading.currentValue}
                </small>
                {reading.hasGapWarning ? <small className="warning-text">проверьте предыдущий месяц</small> : null}
              </span>
              <span role="cell" className="operation-amount money-accrual">
                {reading.consumption}
              </span>
            </div>
          )) : null}
          {meterReadings.length > 0 && summary.meterReadingCount > visibleMeterReadings.length ? <StatusMessage>{formatFinanceVisibleListStatus(visibleMeterReadings.length, summary.meterReadingCount, 'meterReadings')}</StatusMessage> : null}
        </div>
      </div>
      {financeContextMenu ? (
        <div className="context-menu" style={{ left: financeContextMenu.x, top: financeContextMenu.y }} role="menu" aria-label={getFinanceToolbarLabel('contextMenu')} onClick={(event) => event.stopPropagation()} onKeyDown={handleMenuArrowNavigation} onBlur={(event) => { if (!event.currentTarget.contains(event.relatedTarget)) setFinanceContextMenu(null) }}>
          <div className="context-menu-group" role="group">
            <button ref={financeContextMenuFirstItemRef} type="button" role="menuitem" disabled={!canWritePayments} onClick={() => addFinanceRecord(financeContextMenu.section)}>
              <span>{getFinanceContextMenuLabel('add')}</span>
            </button>
          </div>
          <div className="context-menu-separator" role="separator" />
          <div className="context-menu-group" role="group">
            <button type="button" role="menuitem" disabled={!canWritePayments || !financeContextMenu.record || financeContextMenu.record.isCanceled} onClick={() => financeContextMenu.record ? editFinanceRecord(financeContextMenu.section, financeContextMenu.record, financeContextMenuTriggerRef.current) : undefined}>
              <span>{getFinanceContextMenuLabel('edit')}</span>
            </button>
            <button className="context-menu-danger" type="button" role="menuitem" disabled={!canWritePayments || !financeContextMenu.record || financeContextMenu.record.isCanceled} onClick={() => financeContextMenu.record ? deleteFinanceRecord(financeContextMenu.section, financeContextMenu.record) : undefined}>
              <span>{getFinanceContextMenuLabel('delete')}</span>
            </button>
            <button type="button" role="menuitem" disabled={!canWritePayments || !financeContextMenu.record?.isCanceled} onClick={() => financeContextMenu.record ? restoreFinanceRecord(financeContextMenu.section, financeContextMenu.record) : undefined}>
              <span>{getFinanceContextMenuLabel('restore')}</span>
            </button>
          </div>
        </div>
      ) : null}
      {cancelFinanceTarget ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => {
          if (saving !== getCancelFinanceSavingScope(cancelFinanceTarget)) {
            closeCancelFinanceDialog()
          }
        }}>
          <section ref={cancelFinanceDialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="finance-cancel-title" aria-describedby="finance-cancel-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Отмена записи</p>
                <h3 id="finance-cancel-title">{getCancelFinanceTitle(cancelFinanceTarget)}</h3>
                <p>{getCancelFinanceObjectLabel(cancelFinanceTarget)}</p>
              </div>
              <button className="icon-button" type="button" aria-label="Закрыть подтверждение отмены" onClick={closeCancelFinanceDialog} disabled={saving === getCancelFinanceSavingScope(cancelFinanceTarget)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p className="confirmation-text" id="finance-cancel-description">Запись останется в истории и финансовом журнале.</p>
            <FormField label="Причина отмены">
              <textarea
                ref={cancelFinanceReasonRef}
                aria-label="Причина отмены финансовой записи"
                value={cancelFinanceTarget.reason}
                onChange={(event) => {
                  setCancelFinanceReasonError(null)
                  setCancelFinanceTarget((target) => target ? { ...target, reason: event.target.value } : target)
                }}
                placeholder="Например: ошибочный документ, неверная сумма или дубль записи"
                required={actionCommentsRequired}
              />
            </FormField>
            {cancelFinanceReasonError ? <FormError>{cancelFinanceReasonError}</FormError> : null}
            <div className="detail-dialog-actions">
              <button className="ghost-button" type="button" onClick={closeCancelFinanceDialog} disabled={saving === getCancelFinanceSavingScope(cancelFinanceTarget)}>
                Оставить запись
              </button>
              <button className="secondary-button danger-button" type="button" onClick={() => void confirmCancelFinanceRecord()} disabled={saving === getCancelFinanceSavingScope(cancelFinanceTarget)}>
                <Trash2 size={16} aria-hidden="true" />
                <span>{saving === getCancelFinanceSavingScope(cancelFinanceTarget) ? 'Отменяем...' : 'Отменить запись'}</span>
              </button>
            </div>
          </section>
        </div>
      ) : null}
      {restoreFinanceTarget ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => {
          if (saving !== getRestoreFinanceSavingScope(restoreFinanceTarget)) {
            closeRestoreFinanceDialog()
          }
        }}>
          <section ref={restoreFinanceDialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="finance-restore-title" aria-describedby="finance-restore-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Восстановление записи</p>
                <h3 id="finance-restore-title">{getRestoreFinanceTitle(restoreFinanceTarget)}</h3>
                <p>{getCancelFinanceObjectLabel(restoreFinanceTarget)}</p>
              </div>
              <button className="icon-button" type="button" aria-label="Закрыть подтверждение восстановления" onClick={closeRestoreFinanceDialog} disabled={saving === getRestoreFinanceSavingScope(restoreFinanceTarget)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p className="confirmation-text" id="finance-restore-description">Запись снова появится в рабочих таблицах, расчетах и отчетах. Действие будет записано в общую историю изменений.</p>
            <div className="detail-dialog-actions">
              <button ref={restoreFinanceCancelRef} className="ghost-button" type="button" onClick={closeRestoreFinanceDialog} disabled={saving === getRestoreFinanceSavingScope(restoreFinanceTarget)}>
                Отмена
              </button>
              <button className="secondary-button" type="button" onClick={() => void confirmRestoreFinanceRecord()} disabled={saving === getRestoreFinanceSavingScope(restoreFinanceTarget)}>
                <RotateCcw size={16} aria-hidden="true" />
                <span>{saving === getRestoreFinanceSavingScope(restoreFinanceTarget) ? 'Возвращаем...' : 'Вернуть запись'}</span>
              </button>
            </div>
          </section>
        </div>
      ) : null}
      {financeEditor ? (
        <div className="modal-backdrop" role="presentation" data-testid="finance-editor-backdrop" onMouseDown={() => closeFinanceEditor()}>
          <section
            ref={financeEditorDialogRef}
            className="detail-dialog finance-editor-dialog"
            role="dialog"
            aria-modal="true"
            aria-labelledby="finance-editor-title"
            aria-describedby={financeEditorHasUnsavedChanges ? 'finance-editor-unsaved-changes' : undefined}
            onMouseDown={(event) => event.stopPropagation()}
          >
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">{financeEditor.mode === 'edit' ? getFinanceEditorUiLabel('editMode') : getFinanceEditorUiLabel('createMode')}</p>
                <h3 id="finance-editor-title">{getFinanceEditorTitle(financeEditor.section, financeEditor.mode === 'edit')}</h3>
              </div>
              <button ref={financeEditorCloseButtonRef} className="icon-button" type="button" disabled={saving === 'salary-accruals'} aria-label={getFinanceEditorUiLabel('close')} onClick={() => closeFinanceEditor()}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form className="dictionary-form finance-editor-form" noValidate onSubmit={handleFinanceEditorSubmit}>
              {renderFinanceEditorFields(financeEditor.section)}
              {financeEditorHasUnsavedChanges ? <p className="form-hint" id="finance-editor-unsaved-changes" role="status" aria-live="polite">{getFinanceEditorUiLabel('unsavedHint')}</p> : null}
              <div className="detail-dialog-actions">
                <button className="ghost-button" type="button" disabled={saving === 'salary-accruals'} onClick={() => closeFinanceEditor()}>
                  {getFinanceEditorUiLabel('cancel')}
                </button>
                <button className="secondary-button" type="submit" disabled={!canWritePayments || Boolean(pendingFinanceEditConfirmation) || saving === getFinanceEditorSavingScope(financeEditor.section)}>
                  {saving === 'salary-accruals' ? <LoaderCircle size={16} className="financial-report-button__spinner" aria-hidden="true" /> : null}
                  {saving === 'salary-accruals' ? <span role="status" aria-live="polite">Начисляем зарплату...</span> : financeEditor.mode === 'edit' ? getFinanceEditorUiLabel('save') : getFinanceEditorSubmitLabel(financeEditor.section)}
                </button>
              </div>
            </form>
          </section>
        </div>
      ) : null}
      {pendingFinanceEditConfirmation ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => setPendingFinanceEditConfirmation(null)}>
          <section ref={financeEditConfirmationDialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="finance-edit-confirmation-title" aria-describedby="finance-edit-confirmation-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Проверка изменения</p>
                <h3 id="finance-edit-confirmation-title">Подтвердить изменение платежа?</h3>
                <p>{pendingFinanceEditConfirmation.objectName}</p>
              </div>
              <button className="icon-button" type="button" aria-label="Закрыть подтверждение платежа" onClick={() => setPendingFinanceEditConfirmation(null)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p className="confirmation-text" id="finance-edit-confirmation-description">Изменения — в истории.</p>
            <ChangePreviewList ariaLabel="Изменяемые поля платежа" changes={pendingFinanceEditConfirmation.changes} />
            <div className="detail-dialog-actions contractors-dialog-actions">
              <button ref={financeEditConfirmationCancelRef} className="ghost-button" type="button" onClick={() => setPendingFinanceEditConfirmation(null)}>Отмена</button>
              <button className="secondary-button" type="button" onClick={confirmPendingFinanceEdit} disabled={saving === pendingFinanceEditConfirmation.kind}>
                <Save size={16} aria-hidden="true" />
                <span>{saving === pendingFinanceEditConfirmation.kind ? 'Сохраняем...' : 'Сохранить'}</span>
              </button>
            </div>
          </section>
        </div>
      ) : null}
      {financeEditorCloseConfirmation ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => setFinanceEditorCloseConfirmation(false)}>
          <section ref={financeEditorCloseConfirmationDialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="finance-editor-close-confirmation-title" aria-describedby="finance-editor-close-confirmation-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Черновик</p>
                <h3 id="finance-editor-close-confirmation-title">Закрыть форму без сохранения?</h3>
                <p>{financeEditor ? getFinanceEditorTitle(financeEditor.section, financeEditor.mode === 'edit') : getFinancePanelLabel('section')}</p>
              </div>
              <button className="icon-button" type="button" aria-label="Остаться в форме платежа" onClick={() => setFinanceEditorCloseConfirmation(false)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p className="confirmation-text" id="finance-editor-close-confirmation-description">{getFinanceEditorUiLabel('unsavedConfirm')}</p>
            <div className="detail-dialog-actions">
              <button ref={financeEditorCloseConfirmationCancelRef} className="ghost-button" type="button" onClick={() => setFinanceEditorCloseConfirmation(false)}>
                Остаться
              </button>
              <button className="secondary-button danger-button" type="button" onClick={confirmCloseFinanceEditor}>
                <X size={16} aria-hidden="true" />
                <span>Закрыть без сохранения</span>
              </button>
            </div>
          </section>
        </div>
      ) : null}
      {accrualBreakdown ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => setAccrualBreakdown(null)}>
          <section ref={accrualBreakdownDialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="accrual-breakdown-title" aria-describedby="accrual-breakdown-period" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <h3 id="accrual-breakdown-title">
                  {accrualBreakdown.kind === 'garage' ? 'Разбивка начисления' : 'Разбивка начисления поставщику'}
                </h3>
                <p id="accrual-breakdown-period">{formatMonth(accrualBreakdown.accrual.accountingMonth)}</p>
              </div>
              <button ref={accrualBreakdownCloseButtonRef} className="icon-button" type="button" aria-label="Закрыть разбивку" onClick={() => setAccrualBreakdown(null)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            {accrualBreakdown.kind === 'garage' ? (
              <dl className="detail-grid">
                <div>
                  <dt>Гараж</dt>
                  <dd>{accrualBreakdown.accrual.garageNumber}</dd>
                </div>
                <div>
                  <dt>Владелец</dt>
                  <dd>{accrualBreakdown.accrual.ownerName ?? 'Не указан'}</dd>
                </div>
                <div>
                  <dt>Вид начисления</dt>
                  <dd>{accrualBreakdown.accrual.incomeTypeName}</dd>
                </div>
                {accrualBreakdown.accrual.basis ? (
                  <div>
                    <dt>Основание</dt>
                    <dd>{accrualBreakdown.accrual.basis}</dd>
                  </div>
                ) : null}
                <div>
                  <dt>Источник</dt>
                  <dd>{formatAccrualSource(accrualBreakdown.accrual.source)}</dd>
                </div>
                <div>
                  <dt>Сумма</dt>
                  <dd className="money-accrual">{formatMoney(accrualBreakdown.accrual.amount)}</dd>
                </div>
                <div>
                  <dt>Комментарий</dt>
                  <dd>{accrualBreakdown.accrual.comment ?? 'Нет комментария'}</dd>
                </div>
              </dl>
            ) : (
              <dl className="detail-grid">
                <div>
                  <dt>Поставщик</dt>
                  <dd>{accrualBreakdown.accrual.supplierName}</dd>
                </div>
                <div>
                  <dt>Услуга</dt>
                  <dd>{accrualBreakdown.accrual.expenseTypeName}</dd>
                </div>
                <div>
                  <dt>Источник</dt>
                  <dd>{formatAccrualSource(accrualBreakdown.accrual.source)}</dd>
                </div>
                <div>
                  <dt>Документ</dt>
                  <dd>{accrualBreakdown.accrual.documentNumber ?? 'Не указан'}</dd>
                </div>
                <div>
                  <dt>Сумма</dt>
                  <dd className="money-expense">{formatMoney(accrualBreakdown.accrual.amount)}</dd>
                </div>
                <div>
                  <dt>Комментарий</dt>
                  <dd>{accrualBreakdown.accrual.comment ?? 'Нет комментария'}</dd>
                </div>
              </dl>
            )}
          </section>
        </div>
      ) : null}
      {paymentsPrototypeDialog === 'bank' ? (
        <BankDepositPrototypeDialog
          auth={auth}
          financeClient={financeClient}
          onClose={closePaymentsPrototypeDialog}
          onSaved={() => {
            setPaymentsPrototypeRefreshRevision((value) => value + 1)
            closePaymentsPrototypeDialog()
          }}
        />
      ) : null}
    </section>
  )
}

function createGaragePaymentHistoryRowsFromOperations(operations: FinancialOperationDto[]): GaragePaymentHistoryPrototypeRow[] {
  return operations
    .filter((operation) => operation.operationKind === 'income' && operation.garageId)
    .map((operation) => ({
      id: operation.id,
      date: formatDateOnly(operation.operationDate),
      time: formatOperationTime(operation.createdAtUtc),
      serviceAccrualTotal: operation.garageServiceAccrualTotal ?? null,
      amount: operation.amount,
      purpose: operation.incomeTypeName ?? operation.comment ?? 'Поступление',
      serviceDebtAfter: operation.garageServiceDebtAfter == null
        ? null
        : normalizeGarageDebtAfterForHistory(operation.garageServiceDebtAfter),
      debtAfter: normalizeGarageDebtAfterForHistory(operation.garageDebtAfter),
      operation,
    }))
}

function GaragePaymentHistoryDialog({
  id,
  garageNumber,
  rows,
  loading,
  error,
  canWritePayments,
  nestedDialogOpen,
  onRetry,
  onClose,
  onEdit,
  onCancel,
}: {
  id: string
  garageNumber: string
  rows: GaragePaymentHistoryPrototypeRow[]
  loading: boolean
  error: string | null
  canWritePayments: boolean
  nestedDialogOpen: boolean
  onRetry: () => void
  onClose: () => void
  onEdit: (row: GaragePaymentHistoryPrototypeRow, trigger: HTMLButtonElement) => void
  onCancel: (row: GaragePaymentHistoryPrototypeRow, trigger: HTMLButtonElement) => void
}) {
  const dialogActive = !nestedDialogOpen
  const dialogRef = useFocusTrap<HTMLElement>(dialogActive)
  const closeButtonRef = useRef<HTMLButtonElement | null>(null)
  const [position, setPosition] = useState<{ left: number; top: number } | null>(null)
  const dragRef = useRef<{ pointerId: number; startX: number; startY: number; left: number; top: number } | null>(null)
  const titleId = `${id}-title`
  const hintId = `${id}-move-hint`

  useEscapeKey(dialogActive, onClose)
  useEffect(() => closeButtonRef.current?.focus(), [])

  const clampPosition = useCallback((left: number, top: number) => {
    const rect = dialogRef.current?.getBoundingClientRect()
    const width = rect?.width || Math.min(1280, Math.max(window.innerWidth - 32, 0))
    const height = rect?.height || Math.min(620, Math.max(window.innerHeight - 32, 0))
    const margin = 8
    return {
      left: Math.max(margin, Math.min(left, Math.max(window.innerWidth - width - margin, margin))),
      top: Math.max(margin, Math.min(top, Math.max(window.innerHeight - height - margin, margin))),
    }
  }, [dialogRef])

  useEffect(() => {
    function keepDialogInViewport() {
      setPosition((current) => current ? clampPosition(current.left, current.top) : current)
    }
    window.addEventListener('resize', keepDialogInViewport)
    return () => window.removeEventListener('resize', keepDialogInViewport)
  }, [clampPosition])

  function handleDragStart(event: ReactPointerEvent<HTMLElement>) {
    if (event.button !== 0 || (event.target as HTMLElement).closest('button')) return
    const rect = dialogRef.current?.getBoundingClientRect()
    if (!rect) return
    dragRef.current = {
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      left: rect.left,
      top: rect.top,
    }
    event.currentTarget.setPointerCapture?.(event.pointerId)
  }

  function handleDragMove(event: ReactPointerEvent<HTMLElement>) {
    const drag = dragRef.current
    if (!drag || drag.pointerId !== event.pointerId) return
    setPosition(clampPosition(
      drag.left + event.clientX - drag.startX,
      drag.top + event.clientY - drag.startY,
    ))
  }

  function handleDragEnd(event: ReactPointerEvent<HTMLElement>) {
    if (dragRef.current?.pointerId !== event.pointerId) return
    dragRef.current = null
    event.currentTarget.releasePointerCapture?.(event.pointerId)
  }

  function handleDragKeyboard(event: KeyboardEvent<HTMLElement>) {
    if (event.key === 'Home') {
      event.preventDefault()
      setPosition(null)
      return
    }
    let deltaX = 0
    let deltaY = 0
    if (event.key === 'ArrowLeft') deltaX = -1
    else if (event.key === 'ArrowRight') deltaX = 1
    else if (event.key === 'ArrowUp') deltaY = -1
    else if (event.key === 'ArrowDown') deltaY = 1
    else return
    event.preventDefault()
    const rect = dialogRef.current?.getBoundingClientRect()
    if (!rect) return
    const step = event.shiftKey ? 40 : 10
    const current = position ?? { left: rect.left, top: rect.top }
    setPosition(clampPosition(current.left + deltaX * step, current.top + deltaY * step))
  }

  const dialogStyle: CSSProperties | undefined = position
    ? { left: position.left, top: position.top, transform: 'none' }
    : undefined

  return (
    <div className="modal-backdrop payment-history-modal-backdrop" onMouseDown={(event) => {
      if (event.target === event.currentTarget && dialogActive) onClose()
    }}>
      <section
        id={id}
        ref={dialogRef}
        className="detail-dialog garage-payment-history-dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={hintId}
        style={dialogStyle}
      >
        <header
          className="detail-dialog-header garage-payment-history-dialog__drag-handle"
          tabIndex={0}
          aria-label="Переместить окно истории платежей"
          onPointerDown={handleDragStart}
          onPointerMove={handleDragMove}
          onPointerUp={handleDragEnd}
          onPointerCancel={handleDragEnd}
          onDoubleClick={() => setPosition(null)}
          onKeyDown={handleDragKeyboard}
        >
          <div>
            <h2 id={titleId}>История платежей</h2>
            <p>Гараж {garageNumber}</p>
          </div>
          <button ref={closeButtonRef} className="icon-button" type="button" aria-label="Закрыть историю платежей" onClick={onClose}>
            <X size={18} aria-hidden="true" />
          </button>
        </header>
        <p id={hintId} className="visually-hidden">Окно можно перемещать за заголовок стрелками или указателем и изменять его размер за правый нижний край.</p>
        <section className="payments-prototype-card payments-prototype-card--history garage-payment-history-dialog__content" aria-label="История платежей гаража">
          {error ? <AsyncErrorState message={error} onRetry={onRetry} /> : null}
          <table className="payments-prototype-mini-table" aria-label="История платежей гаража">
            <thead>
              <tr>
                <th scope="col">Дата</th>
                <th scope="col">Время</th>
                <th scope="col">Начислено по услуге</th>
                <th scope="col">Оплачено</th>
                <th scope="col">Назначение платежа</th>
                <th scope="col">Долг по услуге после платежа</th>
                <th scope="col">Долг после платежа</th>
                <th scope="col">Действия</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr>
                  <td colSpan={8}><TableLoadingState label="Загружаем историю платежей" /></td>
                </tr>
              ) : rows.length > 0 ? rows.map((row) => (
                <tr key={row.id}>
                  <td>{row.date}</td>
                  <td>{row.time}</td>
                  <td>{row.serviceAccrualTotal == null ? '—' : formatPaymentMoney(row.serviceAccrualTotal)}</td>
                  <td>{formatPaymentMoney(row.amount)}</td>
                  <td>{row.purpose}</td>
                  <td>{row.serviceDebtAfter == null ? '—' : formatPaymentMoney(row.serviceDebtAfter)}</td>
                  <td>{formatPaymentMoney(row.debtAfter)}</td>
                  <td>
                    {row.operation && canWritePayments ? (
                      <div className="table-action-row payments-prototype-history-actions">
                        <button className="icon-button" type="button" title={row.operation.feeCampaignId || row.operation.irregularPaymentId ? 'Целевой платеж изменяется через связанное начисление' : 'Изменить платеж'} aria-label={`Изменить платеж ${row.purpose}`} disabled={Boolean(row.operation.feeCampaignId || row.operation.irregularPaymentId)} onClick={(event) => onEdit(row, event.currentTarget)}>
                          <Pencil size={16} aria-hidden="true" />
                        </button>
                        <button className="icon-button danger-icon-button" type="button" title="Отменить платеж" aria-label={`Отменить платеж ${row.purpose}`} onClick={(event) => onCancel(row, event.currentTarget)}>
                          <Trash2 size={16} aria-hidden="true" />
                        </button>
                      </div>
                    ) : '—'}
                  </td>
                </tr>
              )) : error ? null : (
                <tr>
                  <td colSpan={8}><EmptyState>Платежей пока нет.</EmptyState></td>
                </tr>
              )}
            </tbody>
          </table>
        </section>
      </section>
    </div>
  )
}

function GarageOverdueDebtDialog({
  id,
  garageNumber,
  details,
  loading,
  error,
  onRetry,
  onClose,
}: {
  id: string
  garageNumber: string
  details: GarageOverdueDebtDto | null
  loading: boolean
  error: string | null
  onRetry: () => void
  onClose: () => void
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const closeButtonRef = useRef<HTMLButtonElement | null>(null)
  const [position, setPosition] = useState<{ left: number; top: number } | null>(null)
  const dragRef = useRef<{ pointerId: number; startX: number; startY: number; left: number; top: number } | null>(null)
  const titleId = `${id}-title`
  const hintId = `${id}-move-hint`

  useEscapeKey(true, onClose)
  useEffect(() => closeButtonRef.current?.focus(), [])

  const clampPosition = useCallback((left: number, top: number) => {
    const rect = dialogRef.current?.getBoundingClientRect()
    const width = rect?.width || Math.min(1120, Math.max(window.innerWidth - 32, 0))
    const height = rect?.height || Math.min(520, Math.max(window.innerHeight - 32, 0))
    const margin = 8
    return {
      left: Math.max(margin, Math.min(left, Math.max(window.innerWidth - width - margin, margin))),
      top: Math.max(margin, Math.min(top, Math.max(window.innerHeight - height - margin, margin))),
    }
  }, [dialogRef])

  useEffect(() => {
    function keepDialogInViewport() {
      setPosition((current) => current ? clampPosition(current.left, current.top) : current)
    }
    window.addEventListener('resize', keepDialogInViewport)
    return () => window.removeEventListener('resize', keepDialogInViewport)
  }, [clampPosition])

  function handleDragStart(event: ReactPointerEvent<HTMLElement>) {
    if (event.button !== 0 || (event.target as HTMLElement).closest('button')) return
    const rect = dialogRef.current?.getBoundingClientRect()
    if (!rect) return
    dragRef.current = {
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      left: rect.left,
      top: rect.top,
    }
    event.currentTarget.setPointerCapture?.(event.pointerId)
  }

  function handleDragMove(event: ReactPointerEvent<HTMLElement>) {
    const drag = dragRef.current
    if (!drag || drag.pointerId !== event.pointerId) return
    setPosition(clampPosition(
      drag.left + event.clientX - drag.startX,
      drag.top + event.clientY - drag.startY,
    ))
  }

  function handleDragEnd(event: ReactPointerEvent<HTMLElement>) {
    if (dragRef.current?.pointerId !== event.pointerId) return
    dragRef.current = null
    event.currentTarget.releasePointerCapture?.(event.pointerId)
  }

  function handleDragKeyboard(event: KeyboardEvent<HTMLElement>) {
    if (event.key === 'Home') {
      event.preventDefault()
      setPosition(null)
      return
    }
    let deltaX = 0
    let deltaY = 0
    if (event.key === 'ArrowLeft') deltaX = -1
    else if (event.key === 'ArrowRight') deltaX = 1
    else if (event.key === 'ArrowUp') deltaY = -1
    else if (event.key === 'ArrowDown') deltaY = 1
    else return
    event.preventDefault()
    const rect = dialogRef.current?.getBoundingClientRect()
    if (!rect) return
    const step = event.shiftKey ? 40 : 10
    const current = position ?? { left: rect.left, top: rect.top }
    setPosition(clampPosition(current.left + deltaX * step, current.top + deltaY * step))
  }

  const dialogStyle: CSSProperties | undefined = position
    ? { left: position.left, top: position.top, transform: 'none' }
    : undefined

  return (
    <div className="modal-backdrop payment-history-modal-backdrop" onMouseDown={(event) => {
      if (event.target === event.currentTarget) onClose()
    }}>
      <section
        id={id}
        ref={dialogRef}
        className="detail-dialog garage-payment-history-dialog garage-overdue-debt-dialog"
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={hintId}
        style={dialogStyle}
      >
        <header
          className="detail-dialog-header garage-payment-history-dialog__drag-handle"
          tabIndex={0}
          aria-label="Переместить окно расшифровки просроченной задолженности"
          onPointerDown={handleDragStart}
          onPointerMove={handleDragMove}
          onPointerUp={handleDragEnd}
          onPointerCancel={handleDragEnd}
          onDoubleClick={() => setPosition(null)}
          onKeyDown={handleDragKeyboard}
        >
          <div>
            <h2 id={titleId}>Расшифровка просроченной задолженности</h2>
            <p>Гараж {garageNumber}</p>
          </div>
          <button ref={closeButtonRef} className="icon-button" type="button" aria-label="Закрыть расшифровку просроченной задолженности" onClick={onClose}>
            <X size={18} aria-hidden="true" />
          </button>
        </header>
        <p id={hintId} className="visually-hidden">Окно можно перемещать за заголовок стрелками или указателем и изменять его размер за правый нижний край.</p>
        <section className="garage-payment-history-dialog__content" aria-label="Состав просроченной задолженности гаража">
          {loading ? (
            <TableLoadingState label="Загружаем расшифровку просроченной задолженности" />
          ) : error ? (
            <AsyncErrorState message={error} onRetry={onRetry} />
          ) : details && details.rows.length > 0 ? (
            <div className="table-scroll">
              <table className="garage-overdue-debt-table" aria-label="Расшифровка просроченной задолженности">
                <thead>
                  <tr>
                    <th>Услуга</th>
                    <th>Месяц начисления</th>
                    <th>Срок оплаты</th>
                    <th>Просрочено с</th>
                    <th>Начислено</th>
                    <th>Оплачено</th>
                    <th>Остаток</th>
                  </tr>
                </thead>
                <tbody>
                  {details.rows.map((row, index) => (
                    <tr key={row.accrualId ?? `${row.rowKind}-${index}`}>
                      <td>{row.chargeName ?? row.incomeTypeName}</td>
                      <td>{row.accountingMonth ? formatMonth(row.accountingMonth) : '—'}</td>
                      <td>{row.dueDate ? formatDateOnly(row.dueDate) : '—'}</td>
                      <td>{row.overdueFromDate ? formatDateOnly(row.overdueFromDate) : '—'}</td>
                      <td>{formatPaymentMoney(row.originalAmount)}</td>
                      <td>{formatPaymentMoney(row.paidAmount)}</td>
                      <td className="money-expense">{formatPaymentMoney(row.outstandingAmount)}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <th colSpan={6}>Итого на {formatDateOnly(details.asOfDate)}</th>
                    <th>{formatPaymentMoney(details.total)}</th>
                  </tr>
                </tfoot>
              </table>
            </div>
          ) : (
            <EmptyState>Просроченных начислений не найдено.</EmptyState>
          )}
        </section>
      </section>
    </div>
  )
}

function PaymentsPrototypePanel({
  auth,
  canWritePayments,
  accrualReasonDisplayMode,
  payoutEditEnabled,
  payoutDeleteEnabled,
  dictionaryClient,
  expenseTypes,
  fundsClient,
  financeClient,
  garages,
  incomeTypes,
  irregularPayments,
  loading,
  suppliers,
  staffMembers,
  headingStatus,
  headingNotices,
  onEnsureReferences,
  onOpenDialog,
  onEditGarageAccrual,
  onCancelGarageAccrual,
  refreshRevision,
  initialTarget,
  paymentDisplaySettingsLoaded,
  showGarageDebtPeriodByDefault,
}: {
  auth: AuthResponse
  canWritePayments: boolean
  accrualReasonDisplayMode: AccrualReasonDisplayMode
  payoutEditEnabled: boolean
  payoutDeleteEnabled: boolean
  dictionaryClient: DictionaryClient
  expenseTypes: AccountingTypeDto[]
  fundsClient: FundsClient
  financeClient: FinanceClient
  garages: GarageDto[]
  incomeTypes: AccountingTypeDto[]
  irregularPayments: IrregularPaymentDto[]
  loading: boolean
  suppliers: SupplierDto[]
  staffMembers: StaffMemberDto[]
  headingStatus: string | null
  headingNotices: ReactNode
  onEnsureReferences: () => Promise<boolean>
  onOpenDialog: (dialog: PaymentsPrototypeDialogKey, trigger?: HTMLButtonElement | null) => void
  onEditGarageAccrual: (record: AccrualDto) => void
  onCancelGarageAccrual: (record: AccrualDto) => void
  refreshRevision: number
  initialTarget?: PaymentOpenTarget | null
  paymentDisplaySettingsLoaded: boolean
  showGarageDebtPeriodByDefault: boolean
}) {
  const [actionCommentsRequired] = useActionCommentSettings()
  const [activeTab, setActiveTab] = useState<'income' | 'expense'>(() => loadStoredWorkspaceView(
    workspaceViewStorageKeys.paymentsTab,
    ['income', 'expense'],
    'income',
  ))
  useEffect(() => {
    saveStoredWorkspaceView(workspaceViewStorageKeys.paymentsTab, activeTab)
  }, [activeTab])
  const [garageSearch, setGarageSearch] = useState('')
  const [garageSearchGarages, setGarageSearchGarages] = useState<GarageDto[]>([])
  const [garageSearchLoading, setGarageSearchLoading] = useState(false)
  const [garageSearchError, setGarageSearchError] = useState<string | null>(null)
  const [garageSearchOpen, setGarageSearchOpen] = useState(false)
  const garageSearchWrapRef = useCloseOnOutsidePointer<HTMLDivElement>(garageSearchOpen, setGarageSearchOpen)
  const [selectedGarageId, setSelectedGarageId] = useState<string | null>(null)
  const [accrualActionTarget, setAccrualActionTarget] = useState<GarageAccrualActionTarget | null>(null)
  const selectedGarageIdRef = useRef<string | null>(null)
  const activateGarageRef = useRef<(garage: PaymentsPrototypeGarage) => void>(() => undefined)
  const initialTargetHandledRef = useRef<string | null>(null)
  const selectedGarageRestoreAttemptedRef = useRef(false)
  const [incomeWorksheetRequests] = useState(() => new LatestRequestSequence())
  const incomeWorksheetRequestControllerRef = useRef<AbortController | null>(null)
  const [selectedGarage, setSelectedGarage] = useState<PaymentsPrototypeGarage | null>(null)
  const [overdueDebtDetails, setOverdueDebtDetails] = useState<GarageOverdueDebtDto | null>(null)
  const [overdueDebtLoading, setOverdueDebtLoading] = useState(false)
  const [overdueDebtError, setOverdueDebtError] = useState<string | null>(null)
  const [overdueDebtRefresh, setOverdueDebtRefresh] = useState(0)
  const [incomeWorksheetMonthFrom, setIncomeWorksheetMonthFrom] = useState(() => getPreviousMonthInputValue(getCurrentMonthInputValue()))
  const [incomeWorksheetMonthTo, setIncomeWorksheetMonthTo] = useState(() => getCurrentMonthInputValue())
  const [incomeWorksheetAvailableMonthFrom, setIncomeWorksheetAvailableMonthFrom] = useState(() => getPreviousMonthInputValue(getCurrentMonthInputValue()))
  const [incomeWorksheetAvailableMonthTo, setIncomeWorksheetAvailableMonthTo] = useState(() => getCurrentMonthInputValue())
  const [garageRows, setGarageRows] = useState<GarageIncomePrototypeRow[]>([])
  const [calculationDialogRow, setCalculationDialogRow] = useState<GarageIncomePrototypeRow | null>(null)
  const calculationDialogRef = useFocusTrap<HTMLElement>(Boolean(calculationDialogRow))
  useEscapeKey(Boolean(calculationDialogRow), () => setCalculationDialogRow(null))
  useRestoreFocusOnClose(Boolean(calculationDialogRow))
  const calculationDialogInitialFocusRef = useFocusOnOpen<HTMLButtonElement>(Boolean(calculationDialogRow))
  const [historicalMeterReadingSave, setHistoricalMeterReadingSave] = useState<HistoricalMeterReadingSaveState | null>(null)
  const historicalMeterReadingDialogRef = useFocusTrap<HTMLElement>(Boolean(historicalMeterReadingSave))
  useEscapeKey(Boolean(historicalMeterReadingSave), () => setHistoricalMeterReadingSave(null))
  useRestoreFocusOnClose(Boolean(historicalMeterReadingSave))
  const [overdueDebtDetailsOpen, setOverdueDebtDetailsOpen] = useState(false)
  const [garageWorksheetSummary, setGarageWorksheetSummary] = useState<GarageIncomeWorksheetPeriodSummary | null>(null)
  const [incomeWorksheetColumnWidths, setIncomeWorksheetColumnWidths] = useState(loadIncomeWorksheetColumnWidths)
  const [expenseRows, setExpenseRows] = useState<PaymentPrototypeRow[]>([])
  const [expenseWorksheetColumnWidths, setExpenseWorksheetColumnWidths] = useState(loadExpenseWorksheetColumnWidths)
  const [expenseWorksheetMonthFrom, setExpenseWorksheetMonthFrom] = useState(() => getCurrentMonthInputValue())
  const [expenseWorksheetMonthTo, setExpenseWorksheetMonthTo] = useState(() => getCurrentMonthInputValue())
  const [expenseBankAmount, setExpenseBankAmount] = useState(0)
  const [expenseCashAmount, setExpenseCashAmount] = useState(0)
  const [expenseWorksheetRefreshRevision, setExpenseWorksheetRefreshRevision] = useState(0)
  const [expenseBatchDialogOpen, setExpenseBatchDialogOpen] = useState<boolean | null>(null)
  const [expandedExpenseSupplierRows, setExpandedExpenseSupplierRows] = useState<Record<string, boolean>>({})
  const [expenseSupplierBreakdowns, setExpenseSupplierBreakdowns] = useState<Record<string, ExpenseSupplierBreakdownState>>({})
  const expenseSupplierBreakdownControllersRef = useRef(new Map<string, AbortController>())
  const [historyRows, setHistoryRows] = useState<GaragePaymentHistoryPrototypeRow[]>([])
  const [paymentHistoryOpen, setPaymentHistoryOpen] = useState(false)
  const [paymentHistoryError, setPaymentHistoryError] = useState<string | null>(null)
  const [paymentHistoryRequests] = useState(() => new LatestRequestSequence())
  const paymentHistoryRequestControllerRef = useRef<AbortController | null>(null)
  const paymentHistoryTriggerRef = useRef<HTMLButtonElement | null>(null)
  const overdueDebtDetailsTriggerRef = useRef<HTMLButtonElement | null>(null)
  const incomePaymentWarningControllerRef = useRef<AbortController | null>(null)
  const overdueDebtRefreshControllerRef = useRef<AbortController | null>(null)
  const paymentHistoryId = useId()
  const overdueDebtDetailsId = useId()
  const [paymentError, setPaymentError] = useState<string | null>(null)
  const [garageWorksheetLoadingId, setGarageWorksheetLoadingId] = useState<string | null>(null)
  const [garagePaymentHistoryLoadingId, setGaragePaymentHistoryLoadingId] = useState<string | null>(null)
  const [expenseWorksheetLoading, setExpenseWorksheetLoading] = useState(false)
  const [savingPaymentRowId, setSavingPaymentRowId] = useState<string | null>(null)
  const [savingMeterRowId, setSavingMeterRowId] = useState<string | null>(null)
  const [fullPaymentDialogOpen, setFullPaymentDialogOpen] = useState(false)
  const [fullPaymentQuote, setFullPaymentQuote] = useState<GarageFullPaymentQuoteDto | null>(null)
  const [fullPaymentQuoteLoading, setFullPaymentQuoteLoading] = useState(false)
  const fullPaymentQuoteRequestControllerRef = useRef<AbortController | null>(null)
  const fullPaymentTriggerRef = useRef<HTMLButtonElement | null>(null)
  const fullPaymentReceiptBatchIdRef = useRef<string | null>(null)
  const [garageAccrualDialogOpen, setGarageAccrualDialogOpen] = useState(false)
  const garageAccrualTriggerRef = useRef<HTMLButtonElement | null>(null)
  const [penaltyAccrualDialogOpen, setPenaltyAccrualDialogOpen] = useState(false)
  const penaltyAccrualTriggerRef = useRef<HTMLButtonElement | null>(null)
  const [supplierAccrualDialogPreset, setSupplierAccrualDialogPreset] = useState<SupplierAccrualPrototypeDialogPreset | null>(null)
  const supplierAccrualTriggerRef = useRef<HTMLElement | null>(null)
  const [expenseDialogPreset, setExpenseDialogPreset] = useState<ExpensePrototypeDialogPreset | null>(null)
  const expenseTriggerRef = useRef<HTMLElement | null>(null)
  const [staffPaymentDialogPreset, setStaffPaymentDialogPreset] = useState<StaffPaymentPrototypeDialogPreset | null>(null)
  const staffPaymentTriggerRef = useRef<HTMLElement | null>(null)
  const expenseQuickPaymentRequestRef = useRef<AbortController | null>(null)
  const [openingExpenseQuickPayment, setOpeningExpenseQuickPayment] = useState(false)
  const [salaryAccrualEdit, setSalaryAccrualEdit] = useState<{ staffMemberId: string; name: string; month: string; amount: number } | null>(null)
  const salaryAccrualTriggerRef = useRef<HTMLElement | null>(null)
  const [staffSalaryAdjustmentDialogPreset, setStaffSalaryAdjustmentDialogPreset] = useState<StaffSalaryAdjustmentPrototypeDialogPreset | null>(null)
  const staffSalaryAdjustmentTriggerRef = useRef<HTMLElement | null>(null)
  const [staffSalaryAdjustmentCancel, setStaffSalaryAdjustmentCancel] = useState<StaffSalaryAdjustmentCancelState | null>(null)
  const staffSalaryAdjustmentCancelTriggerRef = useRef<HTMLElement | null>(null)
  const [staffSalaryAdjustmentActionSaving, setStaffSalaryAdjustmentActionSaving] = useState(false)
  const [payoutContextMenu, setPayoutContextMenu] = useState<PayoutContextMenuState | null>(null)
  const payoutContextMenuTriggerRef = useRef<HTMLTableRowElement | null>(null)
  const payoutContextMenuFirstItemRef = useFocusOnOpen<HTMLButtonElement>(Boolean(payoutContextMenu))
  const [payoutCancel, setPayoutCancel] = useState<PayoutCancelState | null>(null)
  const payoutCancelTriggerRef = useRef<HTMLTableRowElement | null>(null)
  const [payoutActionSaving, setPayoutActionSaving] = useState(false)
  const [historyEdit, setHistoryEdit] = useState<GaragePaymentHistoryEditState | null>(null)
  const historyEditTriggerRef = useRef<HTMLButtonElement | null>(null)
  const [historyCancel, setHistoryCancel] = useState<GaragePaymentHistoryCancelState | null>(null)
  const historyCancelTriggerRef = useRef<HTMLButtonElement | null>(null)
  const [historyActionSaving, setHistoryActionSaving] = useState(false)
  const [earlyElectricityPaymentConfirmation, setEarlyElectricityPaymentConfirmation] = useState<EarlyElectricityPaymentConfirmationState | null>(null)
  const earlyElectricityPaymentTriggerRef = useRef<HTMLElement | null>(null)
  const availableGarages = useMemo(() => {
    const uniqueGarages = new Map<string, GarageDto>()
    for (const garage of [...garages, ...garageSearchGarages]) {
      uniqueGarages.set(garage.id, garage)
    }
    return Array.from(uniqueGarages.values())
  }, [garageSearchGarages, garages])
  const realGarageIds = useMemo(
    () => new Set([
      ...availableGarages.filter((garage) => !garage.isArchived).map((garage) => garage.id),
      ...(selectedGarage ? [selectedGarage.id] : []),
    ]),
    [availableGarages, selectedGarage],
  )
  const garageOptions = useMemo<PaymentsPrototypeGarage[]>(
    () => availableGarages
      .filter((garage) => !garage.isArchived)
      .map((garage) => ({
        id: garage.id,
        number: garage.number,
        ownerName: garage.ownerName?.trim() || 'Владелец не указан',
        phone: garage.ownerPhone?.trim() || 'Не указан',
        peopleCount: garage.peopleCount,
        floorCount: garage.floorCount,
        balance: garage.balance,
        overdueDebt: garage.overdueDebt,
      })),
    [availableGarages],
  )
  useEffect(() => {
    if (loading || !initialTarget || initialTargetHandledRef.current === initialTarget.garageId) return
    const availableGarage = garageOptions.find((garage) => garage.id === initialTarget.garageId)
    if (availableGarage) {
      initialTargetHandledRef.current = initialTarget.garageId
      activateGarageRef.current(availableGarage)
      return
    }

    const controller = new AbortController()
    void dictionaryClient.getGarages(auth.accessToken, initialTarget.garageNumber, 20, false, controller.signal)
      .then((foundGarages) => {
        if (controller.signal.aborted || initialTargetHandledRef.current === initialTarget.garageId) return
        const foundGarage = foundGarages.find(({ id, isArchived }) => id === initialTarget.garageId && !isArchived)
        if (!foundGarage) return
        initialTargetHandledRef.current = initialTarget.garageId
        activateGarageRef.current({
          id: foundGarage.id,
          number: foundGarage.number,
          ownerName: foundGarage.ownerName?.trim() || 'Владелец не указан',
          phone: foundGarage.ownerPhone?.trim() || 'Не указан',
          peopleCount: foundGarage.peopleCount,
          floorCount: foundGarage.floorCount,
          balance: foundGarage.balance,
          overdueDebt: foundGarage.overdueDebt,
        })
      })
      .catch(() => undefined)
    return () => controller.abort()
  }, [auth.accessToken, dictionaryClient, garageOptions, initialTarget, loading])
  useEffect(() => {
    if (initialTarget || loading || selectedGarageIdRef.current || selectedGarageRestoreAttemptedRef.current || !shouldRestoreSelectedGarageAfterReload()) return
    const storedGarage = selectedGaragePreference(auth.user.id)
    if (!storedGarage) return

    selectedGarageRestoreAttemptedRef.current = true
    const controller = new AbortController()
    void dictionaryClient.getGarages(auth.accessToken, storedGarage.number, 20, false, controller.signal)
      .then((foundGarages) => {
        if (controller.signal.aborted || selectedGarageIdRef.current) return
        const foundGarage = foundGarages.find(({ id, isArchived }) => id === storedGarage.id && !isArchived)
        if (!foundGarage) {
          selectedGaragePreference(auth.user.id, null)
          return
        }
        activateGarageRef.current({
          ...foundGarage,
          id: foundGarage.id,
          number: foundGarage.number,
          ownerName: foundGarage.ownerName?.trim() || 'Владелец не указан',
          phone: foundGarage.ownerPhone?.trim() || 'Не указан',
        })
      })
      .catch(() => undefined)
    return () => {
      controller.abort()
      if (!selectedGarageIdRef.current) selectedGarageRestoreAttemptedRef.current = false
    }
  }, [auth.accessToken, auth.user.id, dictionaryClient, initialTarget, loading])
  useEffect(() => () => {
    incomeWorksheetRequests.invalidate()
    incomeWorksheetRequestControllerRef.current?.abort()
    paymentHistoryRequests.invalidate()
    paymentHistoryRequestControllerRef.current?.abort()
    fullPaymentQuoteRequestControllerRef.current?.abort()
    incomePaymentWarningControllerRef.current?.abort()
    overdueDebtRefreshControllerRef.current?.abort()
  }, [incomeWorksheetRequests, paymentHistoryRequests])
  useEscapeKey(Boolean(payoutContextMenu), () => setPayoutContextMenu(null))
  useDismissOnWindowClick(Boolean(payoutContextMenu), setPayoutContextMenu)
  useRestoreFocusOnClose(Boolean(payoutContextMenu))
  const selectedGarageBalance = selectedGarage
    ? getGarageBalancePresentation(selectedGarage.balance, selectedGarage.overdueDebt)
    : null
  const selectedGarageOverdueDebt = selectedGarage?.overdueDebt ?? 0
  const normalizedSearch = garageSearch.trim().toLowerCase()
  const garageSearchResults = rankGarageSearchResults(garageOptions, normalizedSearch)
    .slice(0, 20)
  const shouldShowGarageResults = garageSearchOpen
  const garageSearchListId = useId()
  useEffect(() => {
    const query = garageSearch.trim()
    if (!garageSearchOpen) {
      setGarageSearchLoading(false)
      setGarageSearchError(null)
      return
    }

    setGarageSearchLoading(true)
    setGarageSearchError(null)
    return scheduleDebouncedRequest({
      delay: query ? 250 : 0,
      requestTimeout: garageSearchTimeoutMs,
      timeoutError: new Error('Поиск гаражей занял слишком много времени. Повторите запрос.'),
      request: (signal) => dictionaryClient.getGaragesPage
        ? dictionaryClient.getGaragesPage(auth.accessToken, query, 0, 20, false, undefined, undefined, false, {}, signal)
            .then((page) => page.items)
        : dictionaryClient.getGarages(auth.accessToken, query, 20, false, signal),
      onStart: () => {
        setGarageSearchLoading(true)
        setGarageSearchError(null)
      },
      onSuccess: (foundGarages) => {
        setGarageSearchGarages(foundGarages)
        setGarageSearchLoading(false)
      },
      onError: (error) => {
        setGarageSearchError(error instanceof Error ? error.message : 'Не удалось выполнить поиск гаражей.')
        setGarageSearchLoading(false)
      },
    })
  }, [auth.accessToken, dictionaryClient, garageSearch, garageSearchOpen])

  useEffect(() => {
    if (!selectedGarageId || selectedGarageOverdueDebt <= 0) {
      setOverdueDebtDetails(null)
      setOverdueDebtLoading(false)
      setOverdueDebtError(null)
      return
    }

    let cancelled = false
    const controller = new AbortController()
    setOverdueDebtDetails(null)
    setOverdueDebtLoading(true)
    setOverdueDebtError(null)
    void financeClient.getGarageOverdueDebt(auth.accessToken, selectedGarageId, controller.signal)
      .then((details) => {
        if (!cancelled) {
          setOverdueDebtDetails(details)
        }
      })
      .catch((error: unknown) => {
        if (!cancelled) {
          setOverdueDebtError(error instanceof Error ? error.message : 'Не удалось загрузить расшифровку просрочки.')
        }
      })
      .finally(() => {
        if (!cancelled) {
          setOverdueDebtLoading(false)
        }
      })

    return () => {
      cancelled = true
      controller.abort()
    }
  }, [auth.accessToken, financeClient, overdueDebtRefresh, selectedGarageId, selectedGarageOverdueDebt])

  useEffect(() => () => {
    expenseQuickPaymentRequestRef.current?.abort()
  }, [activeTab, auth.accessToken, expenseWorksheetMonthFrom, expenseWorksheetMonthTo])

  useEffect(() => {
    if (activeTab !== 'expense') {
      return
    }

    expenseSupplierBreakdownControllersRef.current.forEach((controller) => controller.abort())
    expenseSupplierBreakdownControllersRef.current.clear()
    setExpandedExpenseSupplierRows({})
    setExpenseSupplierBreakdowns({})

    if (expenseWorksheetMonthFrom > expenseWorksheetMonthTo) {
      setExpenseRows([])
      setExpenseWorksheetLoading(false)
      setPaymentError('Месяц начала формы выплат не может быть позже месяца окончания.')
      return
    }

    let cancelled = false
    const controller = new AbortController()
    setExpenseWorksheetLoading(true)
    setExpenseRows([])
    setExpenseBankAmount(0)
    setExpenseCashAmount(0)
    setPaymentError(null)
    financeClient
      .getExpenseWorksheet(auth.accessToken, expenseWorksheetMonthFrom === expenseWorksheetMonthTo
        ? { accountingMonth: `${expenseWorksheetMonthTo}-01` }
        : {
            monthFrom: `${expenseWorksheetMonthFrom}-01`,
            monthTo: `${expenseWorksheetMonthTo}-01`,
          }, controller.signal)
      .then((worksheet) => {
        if (!cancelled) {
          setExpenseRows(createExpenseRowsFromWorksheet(worksheet))
          setExpenseBankAmount(worksheet.bankAmount)
          setExpenseCashAmount(worksheet.cashAmount)
          setPaymentError(null)
        }
      })
      .catch((error: unknown) => {
        if (!cancelled) {
          setPaymentError(error instanceof Error ? error.message : 'Не удалось загрузить форму выплат.')
        }
      })
      .finally(() => {
        if (!cancelled) {
          setExpenseWorksheetLoading(false)
        }
      })

    return () => {
      cancelled = true
      controller.abort()
    }
  }, [activeTab, auth.accessToken, expenseWorksheetMonthFrom, expenseWorksheetMonthTo, expenseWorksheetRefreshRevision, financeClient, refreshRevision])

  useEffect(() => () => {
    expenseSupplierBreakdownControllersRef.current.forEach((controller) => controller.abort())
    expenseSupplierBreakdownControllersRef.current.clear()
  }, [])

  function activateExpenseTab() {
    if (activeTab !== 'expense') {
      setExpenseWorksheetLoading(true)
    }

    setGarageSearchOpen(false)
    setActiveTab('expense')
  }

  function handleExpenseWorksheetMonthFromChange(value: string) {
    if (!/^\d{4}-\d{2}$/.test(value)) {
      return
    }

    setExpenseWorksheetLoading(true)
    setExpenseWorksheetMonthFrom(value)
  }

  function refreshExpenseWorksheetAfterSave(accountingMonth: string) {
    const requestedMonth = accountingMonth.slice(0, 7)
    setExpenseWorksheetLoading(true)
    setExpandedExpenseSupplierRows({})
    setExpenseSupplierBreakdowns({})
    if (requestedMonth < expenseWorksheetMonthFrom || requestedMonth > expenseWorksheetMonthTo) {
      setExpenseWorksheetMonthFrom(requestedMonth)
      setExpenseWorksheetMonthTo(requestedMonth)
      return
    }

    setExpenseWorksheetRefreshRevision((value) => value + 1)
  }

  function handleExpenseWorksheetMonthToChange(value: string) {
    if (!/^\d{4}-\d{2}$/.test(value)) {
      return
    }

    setExpenseWorksheetLoading(true)
    setExpenseWorksheetMonthTo(value)
  }

  function openDialogFromButton(event: MouseEvent<HTMLButtonElement>, dialog: PaymentsPrototypeDialogKey) {
    event.currentTarget.focus()
    onOpenDialog(dialog, event.currentTarget)
  }

  async function openFullPaymentDialog(event: MouseEvent<HTMLButtonElement>) {
    fullPaymentTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (!selectedGarage || !realGarageIds.has(selectedGarage.id) || !(await onEnsureReferences())) {
      return
    }
    if (selectedGarageIdRef.current !== selectedGarage.id) {
      return
    }

    fullPaymentQuoteRequestControllerRef.current?.abort()
    const controller = new AbortController()
    fullPaymentQuoteRequestControllerRef.current = controller
    setFullPaymentQuoteLoading(true)
    try {
      const quote = await financeClient.getGarageFullPaymentQuote(auth.accessToken, selectedGarage.id, controller.signal)
      if (controller.signal.aborted || fullPaymentQuoteRequestControllerRef.current !== controller || selectedGarageIdRef.current !== selectedGarage.id) {
        return
      }
      setFullPaymentQuote(quote)
      fullPaymentReceiptBatchIdRef.current = crypto.randomUUID()
      setFullPaymentDialogOpen(true)
    } catch (error) {
      if (!controller.signal.aborted && fullPaymentQuoteRequestControllerRef.current === controller && selectedGarageIdRef.current === selectedGarage.id) {
        setPaymentError(error instanceof Error ? error.message : 'Не удалось точно рассчитать полную оплату.')
      }
    } finally {
      if (fullPaymentQuoteRequestControllerRef.current === controller) {
        setFullPaymentQuoteLoading(false)
      }
    }
  }

  function closeFullPaymentDialog() {
    fullPaymentQuoteRequestControllerRef.current?.abort()
    setFullPaymentDialogOpen(false)
    setFullPaymentQuote(null)
    fullPaymentReceiptBatchIdRef.current = null
    restoreFocusAfterClose(fullPaymentTriggerRef)
  }

  async function openGarageAccrualDialog(event: MouseEvent<HTMLButtonElement>) {
    garageAccrualTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setGarageAccrualDialogOpen(true)
    }
  }

  function closeGarageAccrualDialog() {
    setGarageAccrualDialogOpen(false)
    restoreFocusAfterClose(garageAccrualTriggerRef)
  }

  async function openSupplierAccrualDialog(event: MouseEvent<HTMLButtonElement>) {
    supplierAccrualTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setSupplierAccrualDialogPreset({})
    }
  }

  function closeSupplierAccrualDialog() {
    setSupplierAccrualDialogPreset(null)
    restoreFocusAfterClose(supplierAccrualTriggerRef)
  }

  async function openExpenseDialog(event: MouseEvent<HTMLButtonElement>, preset: ExpensePrototypeDialogPreset) {
    expenseTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setExpenseDialogPreset(preset)
    }
  }

  function closeExpenseDialog() {
    setExpenseDialogPreset(null)
    restoreFocusAfterClose(expenseTriggerRef)
  }

  async function openStaffPaymentDialog(event: MouseEvent<HTMLButtonElement>, preset?: StaffPaymentPrototypeDialogPreset) {
    staffPaymentTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setStaffPaymentDialogPreset(preset ?? {})
    }
  }

  function closeStaffPaymentDialog() {
    setStaffPaymentDialogPreset(null)
    restoreFocusAfterClose(staffPaymentTriggerRef)
  }

  async function openExpenseQuickPayment(event: MouseEvent<HTMLButtonElement>, row: PaymentPrototypeRow, rowIndex: number) {
    const trigger = event.currentTarget
    const isStaff = row.rowKind === 'staff'
    let amount = row.closingDebt
    let accountingMonth: string | undefined
    expenseQuickPaymentRequestRef.current?.abort()
    const controller = new AbortController()
    expenseQuickPaymentRequestRef.current = controller
    setOpeningExpenseQuickPayment(true)
    setPaymentError(null)

    try {
      if (expenseWorksheetMonthFrom !== expenseWorksheetMonthTo) {
        const currentMonth = getCurrentMonthInputValue()
        accountingMonth = (expenseWorksheetMonthTo < currentMonth ? currentMonth : expenseWorksheetMonthTo) + '-01'
        const worksheet = await financeClient.getExpenseWorksheet(auth.accessToken, { accountingMonth }, controller.signal)
        if (controller.signal.aborted) return
        const currentRow = createExpenseRowsFromWorksheet(worksheet).find((candidate) => isStaff
          ? candidate.rowKind === 'staff' && candidate.staffMemberId === row.staffMemberId
          : candidate.rowKind === 'supplier' && candidate.supplierId === row.supplierId && candidate.expenseTypeId === row.expenseTypeId)
        amount = currentRow?.closingDebt ?? 0
      }

      if (amount <= 0) {
        setPaymentError('По выбранной строке нет непогашенного остатка для выплаты.')
        return
      }

      if (!(await onEnsureReferences()) || controller.signal.aborted) return
      if (isStaff) {
        staffPaymentTriggerRef.current = trigger
        setStaffPaymentDialogPreset({ staffMemberId: row.staffMemberId ?? undefined, staffMemberName: row.counterparty ?? undefined, accountingMonth, amount, rowIndex })
      } else {
        expenseTriggerRef.current = trigger
        setExpenseDialogPreset({ expensePaymentSource: 'bank', supplierId: row.supplierId ?? undefined, expenseTypeName: row.item, accountingMonth, amount, rowIndex })
      }
    } catch (error) {
      if (!controller.signal.aborted) setPaymentError(error instanceof Error ? error.message : 'Не удалось проверить остаток для выплаты.')
    } finally {
      if (expenseQuickPaymentRequestRef.current === controller) {
        expenseQuickPaymentRequestRef.current = null
        setOpeningExpenseQuickPayment(false)
      }
    }
  }

  async function loadGarageIncomeWorksheet(
    garage: PaymentsPrototypeGarage,
    monthFrom = incomeWorksheetMonthFrom,
    monthTo = incomeWorksheetMonthTo,
    preservedMeter?: Pick<GarageIncomePrototypeRow, 'meterKind' | 'month' | 'meterDraft' | 'meterError'>,
    resolveAvailablePeriod = false,
    minimumAccrualTotal?: number,
    recalculate = true,
  ) {
    incomeWorksheetRequestControllerRef.current?.abort()
    const controller = new AbortController()
    incomeWorksheetRequestControllerRef.current = controller
    const requestId = incomeWorksheetRequests.begin()
    setGarageWorksheetLoadingId(garage.id)
    try {
      let resolvedMonthFrom = monthFrom
      let resolvedMonthTo = monthTo
      let resolvedAvailableMonthFrom = incomeWorksheetAvailableMonthFrom
      let resolvedAvailableMonthTo = incomeWorksheetAvailableMonthTo
      if (resolveAvailablePeriod) {
        const period = await financeClient.getFinancialReportPeriod(auth.accessToken, { garageId: garage.id }, controller.signal)
        if (controller.signal.aborted || !incomeWorksheetRequests.isLatest(requestId) || selectedGarageIdRef.current !== garage.id) {
          return
        }

        resolvedAvailableMonthFrom = period.monthFrom.slice(0, 7)
        resolvedAvailableMonthTo = period.monthTo.slice(0, 7)
        resolvedMonthTo = period.defaultMonthTo?.slice(0, 7) ?? resolvedAvailableMonthTo
        resolvedMonthFrom = showGarageDebtPeriodByDefault
          ? period.defaultMonthFrom?.slice(0, 7) ?? resolvedMonthTo
          : resolvedMonthTo
      }

      const worksheetRequest = {
        monthFrom: `${resolvedMonthFrom}-01`,
        monthTo: `${resolvedMonthTo}-01`,
      }
      const recalculated = Boolean(recalculate && canWritePayments && financeClient.calculateGarageIncomeWorksheet)
      let worksheet = recalculated && financeClient.calculateGarageIncomeWorksheet
        ? await financeClient.calculateGarageIncomeWorksheet(auth.accessToken, garage.id, worksheetRequest, controller.signal)
        : await financeClient.getGarageIncomeWorksheet(auth.accessToken, garage.id, worksheetRequest, controller.signal)
      if (controller.signal.aborted || !incomeWorksheetRequests.isLatest(requestId) || selectedGarageIdRef.current !== garage.id) {
        return
      }

      // Catch-up can create an earlier unpaid annual obligation. Resolve the
      // default period again after that transaction, then read its full range
      // in refresh-only mode: no fee creation, recalculation or explicit filter override.
      if (resolveAvailablePeriod && recalculated) {
        const period = await financeClient.getFinancialReportPeriod(auth.accessToken, { garageId: garage.id }, controller.signal)
        if (controller.signal.aborted || !incomeWorksheetRequests.isLatest(requestId) || selectedGarageIdRef.current !== garage.id) {
          return
        }

        resolvedAvailableMonthFrom = period.monthFrom.slice(0, 7)
        resolvedAvailableMonthTo = period.monthTo.slice(0, 7)
        resolvedMonthTo = period.defaultMonthTo?.slice(0, 7) ?? resolvedAvailableMonthTo
        resolvedMonthFrom = showGarageDebtPeriodByDefault
          ? period.defaultMonthFrom?.slice(0, 7) ?? resolvedMonthTo
          : resolvedMonthTo
        if (`${resolvedMonthFrom}-01` !== worksheetRequest.monthFrom || `${resolvedMonthTo}-01` !== worksheetRequest.monthTo) {
          const calculatedWorksheet = worksheet
          const refreshedWorksheet = await financeClient.getGarageIncomeWorksheet(auth.accessToken, garage.id, {
            monthFrom: `${resolvedMonthFrom}-01`,
            monthTo: `${resolvedMonthTo}-01`,
            refreshOnly: true,
          }, controller.signal)
          if (controller.signal.aborted || !incomeWorksheetRequests.isLatest(requestId) || selectedGarageIdRef.current !== garage.id) {
            return
          }
          worksheet = preserveWorksheetCalculationDiagnostics(calculatedWorksheet, refreshedWorksheet)
        }
      }

      // A save response can race with a worksheet request that started just
      // before the transaction committed. Do not let that older snapshot
      // erase the optimistic accrual already shown to the operator.
      if (minimumAccrualTotal !== undefined && worksheet.accrualTotal + 0.01 < minimumAccrualTotal) {
        return
      }

      setPaymentError(null)

      if (resolveAvailablePeriod) {
        setIncomeWorksheetAvailableMonthFrom(resolvedAvailableMonthFrom)
        setIncomeWorksheetAvailableMonthTo(resolvedAvailableMonthTo)
        setIncomeWorksheetMonthFrom(resolvedMonthFrom)
        setIncomeWorksheetMonthTo(resolvedMonthTo)
      }
      const rows = createGarageIncomeRowsFromWorksheet(worksheet).map((worksheetRow) => (
        preservedMeter
        && worksheetRow.meterKind === preservedMeter.meterKind
        && worksheetRow.month === preservedMeter.month
          ? { ...worksheetRow, meterDraft: preservedMeter.meterDraft, meterError: preservedMeter.meterError }
          : worksheetRow
      ))
      setGarageRows(rows)
      setGarageWorksheetSummary({
        heldAnnualYears: worksheet.heldAnnualYears ?? [],
        openingBalance: worksheet.openingBalance,
        openingDebt: worksheet.openingDebt,
        unrepresentedOpeningDebt: worksheet.unrepresentedOpeningDebt ?? 0,
        accrualTotal: worksheet.accrualTotal,
        incomeTotal: worksheet.incomeTotal,
        advanceTotal: worksheet.advanceTotal ?? 0,
        closingBalance: worksheet.closingBalance,
        closingDebt: worksheet.closingDebt,
      })
      // Opening the worksheet recalculates accruals on the server (a changed tariff,
      // reading or start value), so the garage balance in the card header is reread.
      if (recalculated) {
        void refreshGarageOverdueDebt(garage)
      }
    } catch (error) {
      if (!controller.signal.aborted && incomeWorksheetRequests.isLatest(requestId) && selectedGarageIdRef.current === garage.id) {
        setPaymentError(error instanceof Error ? error.message : 'Не удалось загрузить форму поступлений гаража.')
      }
    } finally {
      if (!controller.signal.aborted && incomeWorksheetRequests.isLatest(requestId) && selectedGarageIdRef.current === garage.id) {
        setGarageWorksheetLoadingId((currentId) => (currentId === garage.id ? null : currentId))
      }
    }
  }

  async function openStaffSalaryAdjustmentDialog(event: MouseEvent<HTMLButtonElement>, adjustmentType: StaffSalaryAdjustmentType) {
    staffSalaryAdjustmentTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setStaffSalaryAdjustmentDialogPreset({ adjustmentType, accountingMonth: expenseWorksheetMonthTo })
    }
  }

  function closeStaffSalaryAdjustmentDialog() {
    setStaffSalaryAdjustmentDialogPreset(null)
    restoreFocusAfterClose(staffSalaryAdjustmentTriggerRef)
  }

  async function openStaffSalaryAdjustmentEdit(
    row: PaymentPrototypeRow,
    item: ExpenseWorksheetSupplierBreakdownEntryDto,
    trigger: HTMLElement,
  ) {
    if (!row.staffMemberId || !item.version || (item.entryKind !== 'bonus' && item.entryKind !== 'penalty')) {
      return
    }
    staffSalaryAdjustmentTriggerRef.current = trigger
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setStaffSalaryAdjustmentDialogPreset({
        adjustmentType: item.entryKind,
        accountingMonth: item.accountingMonth.slice(0, 7),
        record: {
          id: item.id,
          staffMemberId: row.staffMemberId,
          staffMemberName: row.counterparty ?? '',
          accountingMonth: item.accountingMonth,
          adjustmentType: item.entryKind,
          amount: item.amount,
          documentNumber: item.documentNumber,
          reason: item.comment ?? '',
          isCanceled: item.isCanceled,
          cancellationReason: item.cancellationReason,
          version: item.version,
        },
      })
    }
  }

  function openStaffSalaryAdjustmentCancel(
    row: PaymentPrototypeRow,
    item: ExpenseWorksheetSupplierBreakdownEntryDto,
    trigger: HTMLElement,
  ) {
    if (!row.staffMemberId || !item.version || (item.entryKind !== 'bonus' && item.entryKind !== 'penalty')) {
      return
    }
    staffSalaryAdjustmentCancelTriggerRef.current = trigger
    setStaffSalaryAdjustmentCancel({
      adjustment: {
        id: item.id,
        staffMemberId: row.staffMemberId,
        staffMemberName: row.counterparty ?? '',
        accountingMonth: item.accountingMonth,
        adjustmentType: item.entryKind,
        amount: item.amount,
        documentNumber: item.documentNumber,
        reason: item.comment ?? '',
        isCanceled: item.isCanceled,
        cancellationReason: item.cancellationReason,
        version: item.version,
      },
      accountingMonth: item.accountingMonth,
      reason: '',
      error: null,
    })
  }

  function closeStaffSalaryAdjustmentCancel() {
    if (staffSalaryAdjustmentActionSaving) return
    setStaffSalaryAdjustmentCancel(null)
    restoreFocusAfterClose(staffSalaryAdjustmentCancelTriggerRef)
  }

  async function confirmStaffSalaryAdjustmentCancel() {
    if (!staffSalaryAdjustmentCancel?.adjustment.version) return
    const reason = staffSalaryAdjustmentCancel.reason.trim()
    if (actionCommentsRequired && !reason) {
      setStaffSalaryAdjustmentCancel((current) => current ? { ...current, error: 'Укажите причину отмены.' } : current)
      return
    }
    setStaffSalaryAdjustmentActionSaving(true)
    try {
      await financeClient.cancelStaffSalaryAdjustment(auth.accessToken, staffSalaryAdjustmentCancel.adjustment.id, {
        reason,
        expectedVersion: staffSalaryAdjustmentCancel.adjustment.version,
      })
      const month = staffSalaryAdjustmentCancel.accountingMonth
      setStaffSalaryAdjustmentCancel(null)
      refreshExpenseWorksheetAfterSave(month)
    } catch (error) {
      setStaffSalaryAdjustmentCancel((current) => current ? {
        ...current,
        error: error instanceof Error ? error.message : 'Не удалось отменить корректировку зарплаты.',
      } : current)
    } finally {
      setStaffSalaryAdjustmentActionSaving(false)
    }
  }

  function canOpenPayoutContextMenu(row: PaymentPrototypeRow, item?: ExpenseWorksheetSupplierBreakdownEntryDto) {
    if (!canWritePayments || (!payoutEditEnabled && !payoutDeleteEnabled)) return false
    if (item?.entryKind === 'salary') return payoutEditEnabled && Boolean(row.staffMemberId)
    if (item?.entryKind === 'accrual') return payoutEditEnabled && !item.isCanceled && Boolean(row.supplierId && row.expenseTypeId)
    if (item) return !item.isCanceled && Boolean(item.version) && (item.entryKind === 'payment' || item.entryKind === 'bonus' || item.entryKind === 'penalty')
    return row.rowKind === 'episodic' && Boolean(row.operationId && row.operationVersion)
  }

  function openPayoutContextMenu(
    event: MouseEvent<HTMLTableRowElement>,
    row: PaymentPrototypeRow,
    item?: ExpenseWorksheetSupplierBreakdownEntryDto,
  ) {
    if (!canOpenPayoutContextMenu(row, item)) return
    event.preventDefault()
    event.stopPropagation()
    payoutContextMenuTriggerRef.current = event.currentTarget
    setPayoutContextMenu({ row, item, ...fitContextMenuToViewport(event.clientX, event.clientY) })
  }

  function openPayoutContextMenuFromKeyboard(
    event: KeyboardEvent<HTMLTableRowElement>,
    row: PaymentPrototypeRow,
    item?: ExpenseWorksheetSupplierBreakdownEntryDto,
  ) {
    if ((event.key !== 'ContextMenu' && !(event.shiftKey && event.key === 'F10')) || !canOpenPayoutContextMenu(row, item)) return
    event.preventDefault()
    const rect = event.currentTarget.getBoundingClientRect()
    payoutContextMenuTriggerRef.current = event.currentTarget
    setPayoutContextMenu({ row, item, ...fitContextMenuToViewport(rect.left + Math.min(rect.width / 2, 180), rect.top + Math.min(rect.height, 32)) })
  }

  function createPayoutEditRecord(row: PaymentPrototypeRow, item?: ExpenseWorksheetSupplierBreakdownEntryDto): PayoutEditRecord | null {
    const id = item?.id ?? row.operationId
    const expenseTypeId = row.expenseTypeId
    const operationDate = item?.operationDate ?? row.operationDate
    const accountingMonth = item?.accountingMonth ?? row.accountingMonth
    const version = item?.version ?? row.operationVersion
    if (!id || !expenseTypeId || !operationDate || !accountingMonth || !version) return null
    return {
      id,
      supplierId: row.supplierId,
      staffMemberId: row.staffMemberId,
      expenseTypeId,
      expensePaymentType: item?.expensePaymentType ?? row.expensePaymentType ?? 'with_receipt',
      expensePaymentSource: item?.expensePaymentSource ?? row.expensePaymentSource ?? (row.staffMemberId ? 'cash' : 'bank'),
      expenseFundId: item?.expenseFundId,
      counterpartyName: item?.counterpartyName ?? row.counterparty,
      operationDate,
      accountingMonth,
      amount: item?.amount ?? Number(row.paid),
      documentNumber: item?.documentNumber ?? row.documentNumber,
      comment: item?.comment ?? row.comment,
      version,
    }
  }

  async function editPayoutTarget(row: PaymentPrototypeRow, item: ExpenseWorksheetSupplierBreakdownEntryDto | undefined, trigger: HTMLTableRowElement) {
    if (!payoutEditEnabled || !canOpenPayoutContextMenu(row, item)) return
    if (item?.entryKind === 'salary' && row.staffMemberId) {
      salaryAccrualTriggerRef.current = trigger
      setSalaryAccrualEdit({ staffMemberId: row.staffMemberId, name: row.counterparty ?? '', month: item.accountingMonth, amount: item.amount })
      return
    }
    if (item?.entryKind === 'bonus' || item?.entryKind === 'penalty') {
      await openStaffSalaryAdjustmentEdit(row, item, trigger)
      return
    }
    if (item?.entryKind === 'accrual' && row.supplierId && row.expenseTypeId) {
      supplierAccrualTriggerRef.current = trigger
      setPaymentError(null)
      if (await onEnsureReferences()) {
        setSupplierAccrualDialogPreset({
          item,
          row,
        })
      }
      return
    }
    const record = createPayoutEditRecord(row, item)
    if (!record || !(await onEnsureReferences())) return
    setPaymentError(null)
    if (row.staffMemberId) {
      staffPaymentTriggerRef.current = trigger
      setStaffPaymentDialogPreset({ record })
    } else {
      expenseTriggerRef.current = trigger
      setExpenseDialogPreset({ expensePaymentSource: record.expensePaymentSource, record })
    }
  }

  async function editPayoutContextTarget() {
    if (!payoutContextMenu || !payoutEditEnabled) return
    const { row, item } = payoutContextMenu
    const trigger = payoutContextMenuTriggerRef.current
    setPayoutContextMenu(null)
    if (!trigger) return
    await editPayoutTarget(row, item, trigger)
  }

  function deletePayoutContextTarget() {
    if (!payoutContextMenu || !payoutDeleteEnabled) return
    const { row, item } = payoutContextMenu
    const trigger = payoutContextMenuTriggerRef.current
    setPayoutContextMenu(null)
    if (!trigger) return
    if (item?.entryKind === 'bonus' || item?.entryKind === 'penalty') {
      openStaffSalaryAdjustmentCancel(row, item, trigger)
      return
    }
    const id = item?.id ?? row.operationId
    const accountingMonth = item?.accountingMonth ?? row.accountingMonth
    const version = item?.version ?? row.operationVersion
    if (!id || !accountingMonth || !version) return
    payoutCancelTriggerRef.current = trigger
    setPayoutCancel({
      id,
      version,
      label: row.rowKind === 'staff' ? `выплату сотруднику ${row.counterparty ?? ''}` : `выплату ${row.counterparty ?? row.item}`,
      accountingMonth,
      reason: '',
      error: null,
    })
  }

  async function confirmPayoutCancel() {
    if (!payoutCancel) return
    const reason = payoutCancel.reason.trim()
    if (actionCommentsRequired && !reason) {
      setPayoutCancel({ ...payoutCancel, error: 'Укажите причину удаления выплаты.' })
      return
    }
    setPayoutActionSaving(true)
    try {
      await financeClient.cancelOperation(auth.accessToken, payoutCancel.id, { reason, expectedVersion: payoutCancel.version })
      const accountingMonth = payoutCancel.accountingMonth
      setPayoutCancel(null)
      refreshExpenseWorksheetAfterSave(accountingMonth)
      restoreFocusAfterClose(payoutCancelTriggerRef)
    } catch (error) {
      setPayoutCancel((current) => current ? { ...current, error: error instanceof Error ? error.message : 'Не удалось удалить выплату.' } : current)
    } finally {
      setPayoutActionSaving(false)
    }
  }

  async function loadGaragePaymentHistory(garage: PaymentsPrototypeGarage) {
    paymentHistoryRequestControllerRef.current?.abort()
    const controller = new AbortController()
    paymentHistoryRequestControllerRef.current = controller
    const requestId = paymentHistoryRequests.begin()
    setGaragePaymentHistoryLoadingId(garage.id)
    setPaymentHistoryError(null)
    try {
      const page = await financeClient.getOperationsPage(auth.accessToken, {
        operationKind: 'income',
        garageId: garage.id,
        limit: 100,
      }, controller.signal)
      if (paymentHistoryRequests.isLatest(requestId) && selectedGarageIdRef.current === garage.id) {
        setHistoryRows(createGaragePaymentHistoryRowsFromOperations(page.items))
      }
    } catch (error) {
      if (!controller.signal.aborted && paymentHistoryRequests.isLatest(requestId) && selectedGarageIdRef.current === garage.id) {
        setPaymentHistoryError(error instanceof Error ? error.message : 'История платежей недоступна.')
      }
    } finally {
      if (!controller.signal.aborted && paymentHistoryRequests.isLatest(requestId) && selectedGarageIdRef.current === garage.id) {
        setGaragePaymentHistoryLoadingId((currentId) => (currentId === garage.id ? null : currentId))
      }
    }
  }

  async function refreshGarageOverdueDebt(garage: PaymentsPrototypeGarage) {
    overdueDebtRefreshControllerRef.current?.abort()
    const controller = overdueDebtRefreshControllerRef.current = new AbortController()
    try {
      const details = await financeClient.getGarageOverdueDebt(auth.accessToken, garage.id, controller.signal)
      if (!controller.signal.aborted && selectedGarageIdRef.current === garage.id) {
        setSelectedGarage((currentGarage) => currentGarage?.id === garage.id
          ? { ...currentGarage, overdueDebt: details.total, balance: details.balance ?? currentGarage.balance }
          : currentGarage)
        setOverdueDebtDetails(details.total > 0 ? details : null)
        setOverdueDebtError(null)
      }
      return true
    } catch {
      return controller.signal.aborted
    }
  }

  function refreshGarageAfterIncomeSave(garage: PaymentsPrototypeGarage) {
    void Promise.all([
      refreshGarageOverdueDebt(garage),
      loadGarageIncomeWorksheet(garage),
      paymentHistoryOpen ? loadGaragePaymentHistory(garage) : Promise.resolve(),
    ]).then(([overdueDebtRefreshed]) => {
      if (!overdueDebtRefreshed && selectedGarageIdRef.current === garage.id) {
        setPaymentError(garageRefreshError)
      }
    })
  }

  const refreshGarageAfterExternalSave = useEffectEvent(() => {
    if (!selectedGarage) return
    const garage = selectedGarage
    void Promise.all([
      loadGarageIncomeWorksheet(garage, incomeWorksheetMonthFrom, incomeWorksheetMonthTo, undefined, false, undefined, false),
      refreshGarageOverdueDebt(garage),
      paymentHistoryOpen ? loadGaragePaymentHistory(garage) : Promise.resolve(),
    ]).then(([, debtRefreshed]) => {
      if (!debtRefreshed && selectedGarageIdRef.current === garage.id) setPaymentError(garageRefreshError)
    })
  })
  const appliedExternalRefreshRef = useRef(refreshRevision)
  useEffect(() => {
    if (appliedExternalRefreshRef.current === refreshRevision) return
    appliedExternalRefreshRef.current = refreshRevision
    refreshGarageAfterExternalSave()
  }, [refreshRevision])

  function refreshGarageAfterAccrualSave(garage: PaymentsPrototypeGarage, accrual: AccrualDto, incomeTypeCode: string) {
    if (selectedGarageIdRef.current !== garage.id) return
    const amount = accrual.amount
    const minimumAccrualTotal = garageWorksheetSummary
      ? roundPaymentMoney(garageWorksheetSummary.accrualTotal + amount)
      : undefined
    setGarageRows((rows) => mergeSavedGarageAccrual(rows, accrual, incomeTypeCode))
    setGarageWorksheetSummary((summary) => summary ? {
      ...summary,
      accrualTotal: roundPaymentMoney(summary.accrualTotal + amount),
      closingBalance: roundPaymentMoney(summary.closingBalance + amount),
      closingDebt: Math.max(roundPaymentMoney(summary.closingBalance + amount), 0),
    } : summary)
    setSelectedGarage((current) => current?.id === garage.id
      ? { ...current, balance: roundPaymentMoney(current.balance + amount) }
      : current)
    const worksheetAndDebtRefresh = loadGarageIncomeWorksheet(
      garage,
      incomeWorksheetMonthFrom,
      incomeWorksheetMonthTo,
      undefined,
      false,
      minimumAccrualTotal,
    ).then(() => refreshGarageOverdueDebt(garage))
    void Promise.all([
      worksheetAndDebtRefresh,
      paymentHistoryOpen ? loadGaragePaymentHistory(garage) : Promise.resolve(),
    ]).then(([overdueDebtRefreshed]) => {
      if (!overdueDebtRefreshed && selectedGarageIdRef.current === garage.id) {
        setPaymentError(garageRefreshError)
      }
    })
  }

  function closePaymentHistory(restoreFocus = true) {
    paymentHistoryRequests.invalidate()
    paymentHistoryRequestControllerRef.current?.abort()
    setPaymentHistoryOpen(false)
    setGaragePaymentHistoryLoadingId(null)
    if (restoreFocus) {
      restoreFocusAfterClose(paymentHistoryTriggerRef)
    } else {
      paymentHistoryTriggerRef.current = null
    }
  }

  function togglePaymentHistory(event: MouseEvent<HTMLButtonElement>) {
    if (!selectedGarage) {
      return
    }

    if (paymentHistoryOpen) {
      closePaymentHistory()
      return
    }

    paymentHistoryTriggerRef.current = event.currentTarget
    setPaymentError(null)
    setHistoryRows([])
    setPaymentHistoryOpen(true)
    void loadGaragePaymentHistory(selectedGarage)
  }

  function closeOverdueDebtDetails(restoreFocus = true) {
    setOverdueDebtDetailsOpen(false)
    if (restoreFocus) {
      restoreFocusAfterClose(overdueDebtDetailsTriggerRef)
    } else {
      overdueDebtDetailsTriggerRef.current = null
    }
  }

  function openOverdueDebtDetails(event: MouseEvent<HTMLButtonElement>) {
    overdueDebtDetailsTriggerRef.current = event.currentTarget
    setOverdueDebtDetailsOpen(true)
  }

  function openHistoryEdit(row: GaragePaymentHistoryPrototypeRow, trigger?: HTMLButtonElement | null) {
    if (!row.operation || !canWritePayments) {
      return
    }

    historyEditTriggerRef.current = trigger ?? null
    setPaymentError(null)
    setHistoryEdit({
      row,
      amount: String(row.operation.amount),
      operationDate: row.operation.operationDate,
      accountingMonth: row.operation.accountingMonth.slice(0, 7),
      documentNumber: row.operation.documentNumber ?? '',
      comment: row.operation.comment ?? '',
      error: null,
    })
  }

  function closeHistoryEditDialog() {
    setHistoryEdit(null)
    restoreFocusAfterClose(historyEditTriggerRef)
  }

  function openHistoryCancel(row: GaragePaymentHistoryPrototypeRow, trigger?: HTMLButtonElement | null) {
    if (!row.operation || !canWritePayments) {
      return
    }

    historyCancelTriggerRef.current = trigger ?? null
    setPaymentError(null)
    setHistoryCancel({ row, reason: '', error: null, negativeFundBalanceRequired: false, negativeFundBalanceConfirmed: false })
  }

  function closeHistoryCancelDialog() {
    setHistoryCancel(null)
    restoreFocusAfterClose(historyCancelTriggerRef)
  }

  async function saveHistoryEdit() {
    if (!historyEdit?.row.operation || !selectedGarage) {
      return
    }

    const operation = historyEdit.row.operation
    const amount = parsePaymentMoney(historyEdit.amount)
    if (!operation.garageId || !operation.incomeTypeId) {
      setHistoryEdit((state) => state ? { ...state, error: 'Не выбран гараж или вид.' } : state)
      return
    }

    if (!Number.isFinite(amount) || amount <= 0) {
      setHistoryEdit((state) => state ? { ...state, error: 'Укажите сумму платежа больше нуля.' } : state)
      return
    }

    setHistoryActionSaving(true)
    setHistoryEdit((state) => state ? { ...state, error: null } : state)
    try {
      await financeClient.updateIncome(auth.accessToken, operation.id, {
        garageId: operation.garageId,
        incomeTypeId: operation.incomeTypeId,
        operationDate: historyEdit.operationDate,
        accountingMonth: `${historyEdit.accountingMonth}-01`,
        amount,
        documentNumber: historyEdit.documentNumber.trim() || undefined,
        comment: historyEdit.comment.trim() || undefined,
        expectedVersion: operation.version,
      })
      const balanceDelta = operation.amount - amount
      setSelectedGarage((currentGarage) => currentGarage?.id === selectedGarage.id
        ? { ...currentGarage, balance: roundPaymentMoney(currentGarage.balance + balanceDelta) }
        : currentGarage)
      closeHistoryEditDialog()
      refreshGarageAfterIncomeSave(selectedGarage)
    } catch (error) {
      setHistoryEdit((state) => state ? { ...state, error: error instanceof Error ? error.message : 'Ошибка изменения.' } : state)
    } finally {
      setHistoryActionSaving(false)
    }
  }

  async function confirmHistoryCancel() {
    if (!historyCancel?.row.operation || !selectedGarage) {
      return
    }

    const reason = historyCancel.reason.trim()
    if ((actionCommentsRequired || historyCancel.negativeFundBalanceConfirmed) && !reason) {
      setHistoryCancel((state) => state ? { ...state, error: 'Укажите причину отмены платежа.' } : state)
      return
    }
    if (historyCancel.negativeFundBalanceRequired && !historyCancel.negativeFundBalanceConfirmed) {
      setHistoryCancel((state) => state ? { ...state, error: 'Подтвердите отрицательный остаток фонда для отмены платежа.' } : state)
      return
    }

    setHistoryActionSaving(true)
    setHistoryCancel((state) => state ? { ...state, error: null } : state)
    try {
      const canceledAmount = historyCancel.row.operation.amount
      await financeClient.cancelOperation(auth.accessToken, historyCancel.row.operation.id, {
        reason,
        expectedVersion: historyCancel.row.operation.version,
        allowNegativeFundBalance: historyCancel.negativeFundBalanceConfirmed,
      })
      setSelectedGarage((currentGarage) => currentGarage?.id === selectedGarage.id
        ? { ...currentGarage, balance: roundPaymentMoney(currentGarage.balance + canceledAmount) }
        : currentGarage)
      closeHistoryCancelDialog()
      refreshGarageAfterIncomeSave(selectedGarage)
    } catch (error) {
      setHistoryCancel((state) => state ? {
        ...state,
        negativeFundBalanceRequired: state.negativeFundBalanceRequired || (error instanceof FinanceApiError && error.code === 'fund_balance_insufficient'),
        error: error instanceof Error ? error.message : 'Ошибка отмены.',
      } : state)
    } finally {
      setHistoryActionSaving(false)
    }
  }

  function activateGarage(garage: PaymentsPrototypeGarage) {
    if (!paymentDisplaySettingsLoaded) return
    const currentMonth = getCurrentMonthInputValue()
    selectedGarageIdRef.current = garage.id
    selectedGaragePreference(auth.user.id, { id: garage.id, number: garage.number })
    incomeWorksheetRequestControllerRef.current?.abort()
    paymentHistoryRequests.invalidate()
    paymentHistoryRequestControllerRef.current?.abort()
    fullPaymentQuoteRequestControllerRef.current?.abort()
    incomePaymentWarningControllerRef.current?.abort()
    overdueDebtRefreshControllerRef.current?.abort()
    setSelectedGarageId(garage.id)
    setSelectedGarage(garage)
    setGarageRows([])
    setGarageWorksheetSummary(null)
    setHistoryRows([])
    closePaymentHistory(false)
    closeOverdueDebtDetails(false)
    setGaragePaymentHistoryLoadingId(null)
    setFullPaymentQuoteLoading(false)
    setFullPaymentQuote(null)
    setFullPaymentDialogOpen(false)
    setPaymentError(null)
    setIncomeWorksheetAvailableMonthFrom(currentMonth)
    setIncomeWorksheetAvailableMonthTo(currentMonth)
    setIncomeWorksheetMonthFrom(currentMonth)
    setIncomeWorksheetMonthTo(currentMonth)
    void loadGarageIncomeWorksheet(garage, currentMonth, currentMonth, undefined, true)
  }
  activateGarageRef.current = activateGarage

  function handleIncomeWorksheetMonthFromChange(value: string) {
    setIncomeWorksheetMonthFrom(value)
    if (selectedGarage) {
      void loadGarageIncomeWorksheet(selectedGarage, value, incomeWorksheetMonthTo)
    }
  }

  function handleIncomeWorksheetMonthToChange(value: string) {
    setIncomeWorksheetMonthTo(value)
    if (selectedGarage) {
      void loadGarageIncomeWorksheet(selectedGarage, incomeWorksheetMonthFrom, value)
    }
  }

  function setIncomeWorksheetPeriod(monthFrom: string, monthTo: string) {
    setIncomeWorksheetMonthFrom(monthFrom)
    setIncomeWorksheetMonthTo(monthTo)
    if (selectedGarage) {
      void loadGarageIncomeWorksheet(selectedGarage, monthFrom, monthTo)
    }
  }

  function handleMeterDraftChange(rowId: string, meterDraft: string) {
    setGarageRows((currentRows) => currentRows.map((row) => row.id === rowId
      ? { ...row, meterDraft, meterError: null }
      : row))
  }

  async function commitGarageMeterReading(row: GarageIncomePrototypeRow, periodOverrideReason?: string) {
    if (
      !selectedGarage
      || !realGarageIds.has(selectedGarage.id)
      || !row.meterKind
      || !financeClient.savePaymentFormMeterReading
    ) {
      return
    }

    const isCurrentMonth = row.month === getCurrentMonthInputValue()
    if (!isCurrentMonth && !hasPermission(auth, permissions.historicalMeterReadingsCorrect)) {
      setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id
        ? { ...currentRow, meterError: 'Для показаний вне текущего месяца требуется право исторической корректировки.' }
        : currentRow))
      return
    }
    if (!isCurrentMonth && periodOverrideReason === undefined) {
      setHistoricalMeterReadingSave({ row, reason: '', error: null })
      return
    }

    const normalizedMeterDraft = row.meterDraft.trim().replace(',', '.')
    if (!normalizedMeterDraft) {
      setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id
        ? { ...currentRow, meterError: 'Введите показание счетчика вручную.' }
        : currentRow))
      return
    }

    const currentValue = Number(normalizedMeterDraft)
    const validationErrors = getMeterReadingValidationErrors({
      garageId: selectedGarage.id,
      meterKind: row.meterKind,
      accountingMonth: `${row.month}-01`,
      readingDate: row.meterReadingDate ?? getLocalDateInputValue(),
      currentValue,
    })
    if (validationErrors.length > 0) {
      setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id
        ? { ...currentRow, meterError: validationErrors[0] }
        : currentRow))
      return
    }

    setSavingMeterRowId(row.id)
    setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id
      ? { ...currentRow, meterError: null }
      : currentRow))
    try {
      const comment = `Показание из формы поступлений: ${row.service} ${row.monthLabel}`
      const savedReading = !isCurrentMonth && row.meterReadingId && row.meterReadingVersion && financeClient.correctHistoricalMeterReading
        ? await financeClient.correctHistoricalMeterReading(auth.accessToken, row.meterReadingId, {
            readingDate: row.meterReadingDate ?? getLocalDateInputValue(),
            currentValue,
            comment,
            reason: periodOverrideReason?.trim() || undefined,
            expectedVersion: row.meterReadingVersion,
          })
        : await financeClient.savePaymentFormMeterReading(auth.accessToken, {
            garageId: selectedGarage.id,
            meterKind: row.meterKind,
            accountingMonth: `${row.month}-01`,
            readingDate: row.meterReadingDate ?? getLocalDateInputValue(),
            currentValue,
            comment,
            meterReadingId: row.meterReadingId ?? undefined,
            expectedVersion: row.meterReadingVersion ?? undefined,
            periodOverrideReason: isCurrentMonth ? undefined : periodOverrideReason?.trim() || undefined,
          })
      if (selectedGarageIdRef.current !== selectedGarage.id) {
        return
      }

      setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id
        ? {
            ...currentRow,
            meter: savedReading.currentValue,
            meterDraft: String(savedReading.currentValue),
            difference: savedReading.consumption,
            meterReadingId: savedReading.id,
            meterReadingVersion: savedReading.version,
            meterReadingDate: savedReading.readingDate,
            meterRequired: false,
            meterError: null,
          }
        : currentRow))
      setHistoricalMeterReadingSave(null)
      void loadGarageIncomeWorksheet(selectedGarage, incomeWorksheetMonthFrom, incomeWorksheetMonthTo)
    } catch (error) {
      if (selectedGarageIdRef.current !== selectedGarage.id) {
        return
      }

      const meterError = error instanceof Error ? error.message : 'Не удалось сохранить показание. Повторите попытку.'
      setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id
        ? { ...currentRow, meterError }
        : currentRow))
      if (error instanceof FinanceApiError && error.code === 'meter_reading_conflict') {
        await loadGarageIncomeWorksheet(selectedGarage, incomeWorksheetMonthFrom, incomeWorksheetMonthTo, {
          meterKind: row.meterKind,
          month: row.month,
          meterDraft: row.meterDraft,
          meterError,
        })
      }
    } finally {
      setSavingMeterRowId((currentRowId) => (currentRowId === row.id ? null : currentRowId))
    }
  }

  async function confirmHistoricalMeterReadingSave() {
    if (!historicalMeterReadingSave) {
      return
    }

    await commitGarageMeterReading(historicalMeterReadingSave.row, '')
  }

  function selectFirstGarageResult() {
    if (paymentDisplaySettingsLoaded && garageSearchResults.length > 0) {
      activateGarage(garageSearchResults[0])
      setGarageSearch('')
      setGarageSearchOpen(false)
    }
  }

  function handlePaymentDraftChange(rowId: string, value: string) {
    setPaymentError(null)
    setGarageRows((currentRows) => currentRows.map((row) => row.id === rowId ? { ...row, paymentDraft: value } : row))
  }

  function formatPaymentDraft(rowId: string) {
    setGarageRows((currentRows) => currentRows.map((row) => row.id === rowId
      ? { ...row, paymentDraft: formatPaymentMoney(row.paymentDraft) }
      : row))
  }

  function findIncomeTypeForPayment(
    serviceName: string,
    incomeTypeId?: string | null,
    meterKind?: GarageIncomePrototypeRow['meterKind'],
  ): GaragePaymentIncomeType | null {
    const normalizedService = serviceName.trim().toLocaleLowerCase('ru-RU')
    const activeIncomeTypes = incomeTypes.filter((incomeType) => !incomeType.isArchived)

    return activeIncomeTypes.find((incomeType) => incomeType.id === incomeTypeId)
      ?? activeIncomeTypes.find((incomeType) => incomeType.name.trim().toLocaleLowerCase('ru-RU') === normalizedService)
      ?? activeIncomeTypes.find((incomeType) => {
        const normalizedTypeName = incomeType.name.trim().toLocaleLowerCase('ru-RU')
        return normalizedTypeName.length > 0 && (normalizedTypeName.includes(normalizedService) || normalizedService.includes(normalizedTypeName))
      })
      ?? (incomeTypeId ? { id: incomeTypeId, code: meterKind ?? null } : null)
  }

  async function commitGaragePayment(row: GarageIncomePrototypeRow, warningConfirmed = false) {
    if (isFeePaymentClosed(row)) return
    const amount = parsePaymentMoney(row.paymentDraft)
    if (!Number.isFinite(amount) || amount <= 0) {
      return
    }

    if (!selectedGarage || !realGarageIds.has(selectedGarage.id)) {
      setPaymentError('Выберите гараж из справочника, чтобы сохранить платеж в истории операций.')
      return
    }

    const incomeType = findIncomeTypeForPayment(row.service, row.incomeTypeId, row.meterKind)
    if (!incomeType) {
      setPaymentError(`Не найден вид поступления для услуги "${row.service}". Добавьте его в справочник и повторите сохранение.`)
      return
    }

    const appliedAmount = Math.min(amount, row.debt)
    const nextPaid = roundPaymentMoney(row.paid + amount)
    const nextAdvance = row.advance + Math.max(amount - appliedAmount, 0)
    const nextDebt = Math.max(row.debt - appliedAmount, 0)
    const accountingMonth = row.month.length === 7 ? `${row.month}-01` : row.month
    setSavingPaymentRowId(row.id)
    setPaymentError(null)
    let warningController: AbortController | null = null

    try {
      if (!warningConfirmed && incomeType.code?.trim().toLowerCase() === 'electricity') {
        const warningTrigger = document.activeElement instanceof HTMLElement ? document.activeElement : null
        incomePaymentWarningControllerRef.current?.abort()
        warningController = incomePaymentWarningControllerRef.current = new AbortController()
        const warning = await financeClient.getIncomePaymentWarning(auth.accessToken, {
          garageId: selectedGarage.id,
          incomeTypeId: incomeType.id,
          operationDate: getLocalDateInputValue(),
        }, warningController.signal)
        if (warningController.signal.aborted) return
        if (warning.requiresConfirmation && warning.previousPaymentDate && warning.daysSincePreviousPayment !== null) {
          earlyElectricityPaymentTriggerRef.current = warningTrigger
          setEarlyElectricityPaymentConfirmation({
            row,
            previousPaymentDate: warning.previousPaymentDate,
            daysSincePreviousPayment: warning.daysSincePreviousPayment,
          })
          return
        }
      }

      const operation = await financeClient.createIncome(auth.accessToken, {
        garageId: selectedGarage.id,
        incomeTypeId: incomeType.id,
        operationDate: getLocalDateInputValue(),
        accountingMonth,
        amount,
        feeCampaignId: row.feeCampaignId ?? undefined,
        irregularPaymentId: row.irregularPaymentId ?? undefined,
        comment: `Платеж из формы поступлений: ${row.service} ${row.monthLabel}`,
      })
      const paymentTime = new Date().toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
      const historyDebtAfter = normalizeGarageDebtAfterForHistory(operation.garageDebtAfter ?? nextDebt)

      setGarageRows((currentRows) => currentRows.map((currentRow) => currentRow.id === row.id ? { ...currentRow, paymentDraft: '', paid: nextPaid, advance: nextAdvance, debt: nextDebt } : currentRow))
      setGarageWorksheetSummary((currentSummary) => currentSummary
        ? {
            ...currentSummary,
            incomeTotal: currentSummary.incomeTotal + amount,
            advanceTotal: currentSummary.advanceTotal + Math.max(amount - appliedAmount, 0),
            closingBalance: currentSummary.closingBalance - amount,
            closingDebt: Math.max(currentSummary.closingDebt - appliedAmount, 0),
          }
        : currentSummary)
      setHistoryRows((currentRows) => [
        {
          id: operation.id,
          date: formatDateOnly(operation.operationDate),
          time: formatOperationTime(operation.createdAtUtc) || paymentTime,
          serviceAccrualTotal: operation.garageServiceAccrualTotal ?? null,
          amount: operation.amount,
          purpose: operation.incomeTypeName ?? row.service,
          serviceDebtAfter: operation.garageServiceDebtAfter == null
            ? null
            : normalizeGarageDebtAfterForHistory(operation.garageServiceDebtAfter),
          debtAfter: historyDebtAfter,
          operation,
        },
        ...currentRows,
      ])
      setSelectedGarage((currentGarage) => currentGarage?.id === selectedGarage.id
        ? { ...currentGarage, balance: roundPaymentMoney(currentGarage.balance - amount) }
        : currentGarage)

      refreshGarageAfterIncomeSave(selectedGarage)
    } catch (error) {
      if (warningController?.signal.aborted) return
      setPaymentError(error instanceof Error ? error.message : 'Не удалось сохранить платеж.')
    } finally {
      setSavingPaymentRowId(null)
    }
  }

  function closeEarlyElectricityPaymentConfirmation() {
    setEarlyElectricityPaymentConfirmation(null)
    restoreFocusAfterClose(earlyElectricityPaymentTriggerRef)
  }

  async function openPenaltyAccrualDialog(event: MouseEvent<HTMLButtonElement>) {
    penaltyAccrualTriggerRef.current = event.currentTarget
    setPaymentError(null)
    if (await onEnsureReferences()) {
      setPenaltyAccrualDialogOpen(true)
    }
  }

  function closePenaltyAccrualDialog() {
    setPenaltyAccrualDialogOpen(false)
    restoreFocusAfterClose(penaltyAccrualTriggerRef)
  }

  function confirmEarlyElectricityPayment(pendingPayment: EarlyElectricityPaymentConfirmationState) {
    const trigger = earlyElectricityPaymentTriggerRef.current
    setEarlyElectricityPaymentConfirmation(null)
    earlyElectricityPaymentTriggerRef.current = null
    void commitGaragePayment(pendingPayment.row, true).finally(() => {
      focusAfterDomUpdate(trigger)
    })
  }

  function getRowsForFullPayment(period: string) {
    return getFullPaymentRows(garageRows, period)
  }

  function getOpeningDebtForFullPayment(period: string) {
    return period === 'full' ? Math.max(garageWorksheetSummary?.unrepresentedOpeningDebt ?? 0, 0) : 0
  }

  async function commitFullGaragePayment(request: FullPaymentPrototypeSubmitRequest) {
    if (!selectedGarage || !realGarageIds.has(selectedGarage.id)) {
      return 'Выберите гараж из справочника, чтобы сохранить полную оплату в истории операций.'
    }

    const authoritativeQuote = request.period === 'full' && fullPaymentQuote?.garageId === selectedGarage.id
      ? fullPaymentQuote
      : null
    const usesAuthoritativeQuote = authoritativeQuote !== null
    const rowsToPay = usesAuthoritativeQuote ? [] : getRowsForFullPayment(request.period)
    const openingDebtToPay = usesAuthoritativeQuote ? 0 : getOpeningDebtForFullPayment(request.period)
    const totalDebtToPay = usesAuthoritativeQuote
      ? roundPaymentMoney(authoritativeQuote.totalAmount)
      : sumPaymentDebt(rowsToPay, openingDebtToPay)
    if (totalDebtToPay <= 0) {
      return 'По выбранному периоду нет задолженности для оплаты.'
    }
    if (!Number.isFinite(request.amount) || request.amount <= 0 || request.amount > totalDebtToPay) {
      return `Сумма оплаты должна быть больше нуля и не выше долга ${formatPaymentMoney(totalDebtToPay)}.`
    }

    const openingDebtPaymentAmount = usesAuthoritativeQuote ? 0 : Math.min(
      Math.max(toMoneyMinorUnits(openingDebtToPay), 0),
      Math.max(toMoneyMinorUnits(request.amount), 0),
    ) / 100
    const amountAfterOpeningDebt = roundPaymentMoney(request.amount - openingDebtPaymentAmount)
    const paymentPlan: Array<{ row: GarageIncomePrototypeRow; incomeType: GaragePaymentIncomeType; amount: number }> = []
    for (const allocation of createFullPaymentAllocations(rowsToPay, amountAfterOpeningDebt)) {
      const row = allocation.row
      const incomeType = findIncomeTypeForPayment(row.service, row.incomeTypeId, row.meterKind)
      if (!incomeType) {
        return `Не найден вид поступления для услуги "${row.service}". Добавьте его в справочник и повторите сохранение.`
      }

      paymentPlan.push({ row, incomeType, amount: allocation.amount })
    }

    const quotedPaymentPlan: Array<{ line: GarageFullPaymentQuoteDto['lines'][number]; amount: number }> = []
    if (usesAuthoritativeQuote) {
      let remainingAmount = Math.max(toMoneyMinorUnits(request.amount), 0)
      for (const line of authoritativeQuote.lines) {
        if (remainingAmount <= 0) {
          break
        }
        const allocatedAmount = Math.min(toMoneyMinorUnits(line.outstandingAmount), remainingAmount)
        if (allocatedAmount > 0) {
          quotedPaymentPlan.push({ line, amount: allocatedAmount / 100 })
          remainingAmount -= allocatedAmount
        }
      }
    }

    if (paymentPlan.length === 0 && quotedPaymentPlan.length === 0 && openingDebtPaymentAmount <= 0) {
      return 'Укажите сумму полной оплаты больше нуля.'
    }

    const receiptBatchId = fullPaymentReceiptBatchIdRef.current ?? crypto.randomUUID()
    fullPaymentReceiptBatchIdRef.current = receiptBatchId
    const paymentPurposes: string[] = []
    const lines = []
    for (const item of quotedPaymentPlan) {
      const label = item.line.isOpeningDebt ? 'Входящий долг' : item.line.incomeTypeName
      const datedLabel = item.line.isOpeningDebt
        ? label
        : `${label} ${formatPaymentPrototypeMonthLabel(item.line.accountingMonth)}`
      lines.push({
        incomeTypeId: item.line.incomeTypeId ?? undefined,
        accountingMonth: item.line.accountingMonth,
        amount: item.amount,
        isOpeningDebt: item.line.isOpeningDebt,
        feeCampaignId: item.line.feeCampaignId ?? undefined,
        irregularPaymentId: item.line.irregularPaymentId ?? undefined,
        comment: item.line.isOpeningDebt
          ? request.comment.trim() || undefined
          : request.comment.trim()
            ? `Полная оплата ${datedLabel}: ${request.comment.trim()}`
            : `Полная оплата ${datedLabel}`,
      })
      paymentPurposes.push(label)
    }

    if (openingDebtPaymentAmount > 0) {
      lines.push({
        accountingMonth: incomeWorksheetMonthFrom.length === 7 ? `${incomeWorksheetMonthFrom}-01` : incomeWorksheetMonthFrom,
        amount: openingDebtPaymentAmount,
        comment: request.comment.trim() || undefined,
        isOpeningDebt: true,
      })
      paymentPurposes.push('Оплата входящего долга')
    }

    for (const item of paymentPlan) {
      lines.push({
        incomeTypeId: item.incomeType.id,
        accountingMonth: item.row.month.length === 7 ? `${item.row.month}-01` : item.row.month,
        amount: item.amount,
        feeCampaignId: item.row.feeCampaignId ?? undefined,
        irregularPaymentId: item.row.irregularPaymentId ?? undefined,
        comment: request.comment.trim()
          ? `Полная оплата ${item.row.service} ${item.row.monthLabel}: ${request.comment.trim()}`
          : `Полная оплата ${item.row.service} ${item.row.monthLabel}`,
      })
      paymentPurposes.push(item.row.service)
    }

    const batch = await financeClient.createFullGaragePayment(auth.accessToken, {
      garageId: selectedGarage.id,
      operationDate: getLocalDateInputValue(),
      receiptBatchId,
      lines,
    })
    const historyItems = batch.operations.map((operation, index) => ({
      operation,
      purposeFallback: paymentPurposes[index]!,
    }))

    const paidByRowId = new Map(paymentPlan.map((item) => [item.row.id, item.amount]))
    setGarageRows((currentRows) => currentRows.map((row) => {
      const paidAmount = paidByRowId.get(row.id)
      return paidAmount ? {
        ...row,
        paymentDraft: '',
        paid: roundPaymentMoney(row.paid + paidAmount),
        debt: Math.max(roundPaymentMoney(row.debt - paidAmount), 0),
      } : row
    }))

    const paymentTime = new Date().toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
    setHistoryRows((currentRows) => [
      ...historyItems.map((item) => {
        const operation = item.operation
        return {
          id: operation.id,
          date: formatDateOnly(operation.operationDate),
          time: formatOperationTime(operation.createdAtUtc) || paymentTime,
          serviceAccrualTotal: operation.garageServiceAccrualTotal ?? null,
          amount: operation.amount,
          purpose: operation.incomeTypeName ?? item.purposeFallback,
          serviceDebtAfter: operation.garageServiceDebtAfter == null
            ? null
            : normalizeGarageDebtAfterForHistory(operation.garageServiceDebtAfter),
          debtAfter: normalizeGarageDebtAfterForHistory(operation.garageDebtAfter),
          operation,
        }
      }),
      ...currentRows,
    ])

    setSelectedGarage((currentGarage) => currentGarage?.id === selectedGarage.id
      ? { ...currentGarage, balance: roundPaymentMoney(currentGarage.balance - request.amount) }
      : currentGarage)

    refreshGarageAfterIncomeSave(selectedGarage)

    return null
  }

  async function commitGarageAccrual(request: GarageAccrualPrototypeSubmitRequest) {
    if (!selectedGarage || !realGarageIds.has(selectedGarage.id)) {
      return 'Выберите гараж из справочника, чтобы сохранить начисление в истории операций.'
    }

    const normalizedBasis = request.basis.trim().toLocaleLowerCase('ru-RU')
    const irregularPayment = irregularPayments.find((item) => item.isActive && !item.isArchived && item.name.trim().toLocaleLowerCase('ru-RU') === normalizedBasis) ?? null

    const savedAccrual = await financeClient.createIrregularAccrual(auth.accessToken, {
      garageId: selectedGarage.id,
      irregularPaymentId: irregularPayment?.id,
      basis: request.basis.trim(),
      amount: request.amount,
      accountingMonth: request.accountingMonth,
      comment: request.comment.trim() || undefined,
    })
    refreshGarageAfterAccrualSave(selectedGarage, savedAccrual, 'other_payments')
    return null
  }

  async function commitPenaltyAccrual(request: PenaltyAccrualPrototypeSubmitRequest) {
    if (!selectedGarage || !realGarageIds.has(selectedGarage.id)) {
      return 'Выберите гараж из справочника, чтобы начислить штраф.'
    }

    const penaltyIncomeType = incomeTypes.find((incomeType) => incomeType.code === 'penalty' && incomeType.isSystem && !incomeType.isArchived) ?? null
    if (!penaltyIncomeType) {
      return 'Системный вид поступления «Штраф» не настроен. Обратитесь к администратору.'
    }

    const savedAccrual = await financeClient.createAccrual(auth.accessToken, {
      garageId: selectedGarage.id,
      incomeTypeId: penaltyIncomeType.id,
      accountingMonth: request.accountingMonth,
      amount: request.amount,
      source: 'manual',
      comment: request.reason.trim(),
    })
    refreshGarageAfterAccrualSave(selectedGarage, savedAccrual, 'penalty')
    return null
  }

  async function commitExpensePayment(request: ExpensePrototypeSubmitRequest) {
    const expenseType = expenseTypes.find((item) => item.id === request.expenseTypeId && !item.isArchived) ?? null
    if (!expenseType) {
      return 'Выберите услугу или статью выплаты.'
    }

    const supplier = request.supplierId
      ? suppliers.find((item) => item.id === request.supplierId && !item.isArchived) ?? null
      : null
    if (request.expensePaymentSource === 'bank' && !supplier) {
      return 'Для выплаты с банковского счёта выберите поставщика.'
    }
    const payload = {
      supplierId: supplier?.id,
      counterpartyName: request.expensePaymentSource === 'cash' ? request.counterpartyName.trim() || undefined : undefined,
      expenseTypeId: expenseType.id,
      expensePaymentType: request.expensePaymentType,
      expensePaymentSource: request.expensePaymentSource,
      expenseFundId: request.expenseFundId || undefined,
      confirmNegativeFundBalance: request.confirmNegativeFundBalance,
      operationDate: request.operationDate,
      accountingMonth: request.accountingMonth,
      amount: request.amount,
      documentNumber: request.documentNumber.trim() || undefined,
      comment: request.comment.trim() || undefined,
      expectedVersion: expenseDialogPreset?.record?.version,
    }
    if (expenseDialogPreset?.record) {
      await financeClient.updateExpense(auth.accessToken, expenseDialogPreset.record.id, payload)
    } else {
      await financeClient.createExpense(auth.accessToken, payload)
    }

    refreshExpenseWorksheetAfterSave(request.accountingMonth)

    return null
  }

  async function commitStaffPayment(request: StaffPaymentPrototypeSubmitRequest) {
    const staffMember = staffMembers.find((item) => item.id === request.staffMemberId && !item.isArchived) ?? null
    if (!staffMember) {
      return 'Выберите сотрудника из справочника персонала.'
    }

    const payload = {
      staffMemberId: staffMember.id,
      expensePaymentSource: request.expensePaymentSource,
      operationDate: request.operationDate,
      accountingMonth: request.accountingMonth,
      amount: request.amount,
      documentNumber: request.documentNumber.trim() || undefined,
      comment: request.comment.trim() || undefined,
    }
    if (staffPaymentDialogPreset?.record) {
      await financeClient.updateStaffPayment(auth.accessToken, staffPaymentDialogPreset.record.id, {
        ...payload,
        expectedVersion: staffPaymentDialogPreset.record.version,
      })
    } else {
      await financeClient.createStaffPayment(auth.accessToken, payload)
    }

    refreshExpenseWorksheetAfterSave(request.accountingMonth)

    return null
  }

  async function commitStaffSalaryAdjustment(request: StaffSalaryAdjustmentPrototypeSubmitRequest) {
    const staffMember = staffMembers.find((item) => item.id === request.staffMemberId && !item.isArchived) ?? null
    if (!staffMember) {
      return 'Выберите сотрудника из справочника персонала.'
    }

    const payload = {
      staffMemberId: staffMember.id,
      accountingMonth: request.accountingMonth,
      adjustmentType: request.adjustmentType,
      amount: request.amount,
      documentNumber: request.documentNumber.trim() || undefined,
      reason: request.reason.trim(),
    }
    const editedRecord = staffSalaryAdjustmentDialogPreset?.record
    if (editedRecord?.version) {
      await financeClient.updateStaffSalaryAdjustment(auth.accessToken, editedRecord.id, {
        ...payload,
        expectedVersion: editedRecord.version,
      })
    } else {
      await financeClient.createStaffSalaryAdjustment(auth.accessToken, payload)
    }

    refreshExpenseWorksheetAfterSave(request.accountingMonth)

    return null
  }

  async function commitSupplierAccrual(request: SupplierAccrualPrototypeSubmitRequest) {
    const supplier = suppliers.find((item) => item.id === request.supplierId && !item.isArchived) ?? null
    if (!supplier) {
      return 'Выберите поставщика из справочника.'
    }

    const editedItem = supplierAccrualDialogPreset?.item
    const editedRow = supplierAccrualDialogPreset?.row
    const keepsOriginalService = editedItem && editedRow?.supplierId === request.supplierId && editedRow.expenseTypeId === request.expenseTypeId
    const expenseType = expenseTypes.find((item) => item.id === request.expenseTypeId && !item.isArchived)
    if (!keepsOriginalService && !expenseType) {
      return 'Для выбранного поставщика не настроена услуга начисления.'
    }

    const payload: CreateSupplierAccrualRequest = {
      supplierId: supplier.id,
      expenseTypeId: request.expenseTypeId,
      accountingMonth: request.accountingMonth,
      amount: request.amount,
      source: request.source,
      documentNumber: request.documentNumber.trim() || undefined,
      comment: request.comment.trim() || undefined,
    }
    const accrual = editedItem
      ? await financeClient.updateSupplierAccrual(auth.accessToken, editedItem.id, payload)
      : await financeClient.createSupplierAccrual(auth.accessToken, payload)

    if (editedItem) {
      refreshExpenseWorksheetAfterSave(request.accountingMonth)
      return null
    }

    const requestedMonth = accrual.accountingMonth.slice(0, 7)
    if (requestedMonth < expenseWorksheetMonthFrom || requestedMonth > expenseWorksheetMonthTo) {
      refreshExpenseWorksheetAfterSave(accrual.accountingMonth)
      return null
    }

    const supplierRowName = supplier.name
    const expenseTypeRowName = expenseType?.name ?? accrual.expenseTypeName
    const newSupplierRow: PaymentPrototypeRow = {
      rowKind: 'supplier',
      supplierId: accrual.supplierId,
      expenseTypeId: accrual.expenseTypeId,
      item: expenseTypeRowName,
      counterparty: supplierRowName,
      expenseFundName: accrual.expenseFundName ?? (supplier.expenseTypeId === accrual.expenseTypeId ? supplier.expenseFundName : null),
      openingDebt: 0,
      openingAdvance: 0,
      closingDebt: accrual.amount,
      closingAdvance: 0,
      cost: accrual.amount,
      paid: 0,
      balance: accrual.amount,
      collected: '',
      difference: '',
      action: true,
    }

    setExpenseRows((currentRows) => {
      let updated = false
      const nextRows = currentRows.map((row) => {
        if (row.supplierId !== accrual.supplierId || row.expenseTypeId !== accrual.expenseTypeId) {
          return row
        }

        updated = true
        const cost = (+row.cost || 0) + accrual.amount
        const paid = +row.paid || 0
        const closing = calculateExpenseWorksheetClosingBalance(row.openingDebt, row.openingAdvance, cost, paid)
        const debt = closing.debt
        return { ...row, cost, balance: debt, closingDebt: debt, closingAdvance: closing.advance, action: debt > 0 }
      })

      if (updated) {
        return nextRows
      }

      return [
        ...nextRows,
        newSupplierRow,
      ]
    })

    const breakdownKey = getExpenseSupplierBreakdownKey(newSupplierRow)
    if (breakdownKey && expandedExpenseSupplierRows[breakdownKey]) {
      const existingValue = expenseSupplierBreakdowns[breakdownKey]?.value
      if (existingValue && 'supplierId' in existingValue) {
        setExpenseSupplierBreakdowns((current) => {
          const state = current[breakdownKey]
          const value = state?.value
          if (!state || !value || !('supplierId' in value)) return current
          const previousEntry = value.items.find((item) => item.id === accrual.id)
          const entry = {
            id: accrual.id,
            entryKind: 'accrual',
            accountingMonth: accrual.accountingMonth,
            operationDate: null,
            amount: accrual.amount,
            documentNumber: accrual.documentNumber,
            comment: accrual.comment,
            source: accrual.source,
            isCanceled: accrual.isCanceled,
          }
          return {
            ...current,
            [breakdownKey]: {
              ...state,
              value: {
                ...value,
                accrualTotal: roundPaymentMoney(value.accrualTotal + accrual.amount - (previousEntry?.amount ?? 0)),
                totalCount: previousEntry
                  ? value.totalCount
                  : value.totalCount + 1,
                items: [entry, ...value.items.filter((item) => item.id !== accrual.id)],
              },
            },
          }
        })
      } else {
        void loadExpenseSupplierBreakdown(newSupplierRow)
      }
    }

    return null
  }

  const groupedGarageRows = garageRows.reduce<Array<{ month: string; monthLabel: string; rows: GarageIncomePrototypeRow[] }>>((groups, row) => {
    const existingGroup = groups.find((group) => group.month === row.month)
    if (existingGroup) {
      existingGroup.rows.push(row)
    } else {
      groups.push({ month: row.month, monthLabel: row.monthLabel, rows: [row] })
    }
    return groups
  }, [])

  const paymentTotal = garageWorksheetSummary?.accrualTotal ?? garageRows.reduce((sum, row) => sum + row.accrued, 0)
  const paidTotal = garageWorksheetSummary?.incomeTotal ?? garageRows.reduce((sum, row) => sum + row.paid, 0)
  const openingBalanceTotal = toSignedGarageNetBalance(garageWorksheetSummary?.openingBalance ?? 0)
  const closingBalanceTotal = garageWorksheetSummary
    ? toSignedGarageNetBalance(garageWorksheetSummary.closingBalance)
    : toSignedGarageSplitBalance(
        garageRows.reduce((sum, row) => sum + row.debt, 0),
        garageRows.reduce((sum, row) => sum + row.advance, 0),
      )
  const fullPaymentRowsDebt = sumPaymentDebt(getRowsForFullPayment('full'))
  const selectedGarageFullPaymentQuote = fullPaymentQuote && fullPaymentQuote.garageId === selectedGarage?.id
    ? fullPaymentQuote
    : null
  const fullPaymentAccountingMonthThrough = selectedGarageFullPaymentQuote?.accountingMonthThrough?.slice(0, 7) ?? null
  const authoritativeFullPaymentDebt = selectedGarageFullPaymentQuote
    ? roundPaymentMoney(selectedGarageFullPaymentQuote.totalAmount)
    : roundPaymentMoney(fullPaymentRowsDebt + getOpeningDebtForFullPayment('full'))
  const fallbackFullPaymentLines: FullPaymentPrototypePlanLine[] = [
    ...(getOpeningDebtForFullPayment('full') > 0 ? [{
      key: 'opening-debt',
      label: 'Входящий долг',
      periodLabel: formatPaymentPrototypeMonthLabel(incomeWorksheetMonthFrom),
      amount: getOpeningDebtForFullPayment('full'),
    }] : []),
    ...createFullPaymentAllocations(getRowsForFullPayment('full'), fullPaymentRowsDebt).map(({ row, amount }) => ({
      key: row.id,
      label: row.service,
      periodLabel: row.monthLabel,
      amount,
    })),
  ]
  const authoritativeFullPaymentLines: FullPaymentPrototypePlanLine[] = selectedGarageFullPaymentQuote
    ? selectedGarageFullPaymentQuote.lines.map((line, index) => ({
        key: `${line.isOpeningDebt ? 'opening' : line.incomeTypeId ?? 'income'}-${line.accountingMonth}-${line.feeCampaignId ?? line.irregularPaymentId ?? index}`,
        label: line.isOpeningDebt ? 'Входящий долг' : line.incomeTypeName,
        periodLabel: formatPaymentPrototypeMonthLabel(line.accountingMonth),
        amount: roundPaymentMoney(line.outstandingAmount),
      }))
    : fallbackFullPaymentLines
  const fullPaymentPeriodOptions = [
    { value: 'full', label: 'Полный расчет', debt: authoritativeFullPaymentDebt, lines: authoritativeFullPaymentLines },
    ...groupedGarageRows.filter((group) => !fullPaymentAccountingMonthThrough || group.month <= fullPaymentAccountingMonthThrough).map((group) => {
      const rows = getRowsForFullPayment(group.month)
      const debt = sumPaymentDebt(rows)
      return {
        value: group.month,
        label: group.monthLabel,
        debt,
        lines: createFullPaymentAllocations(rows, debt).map(({ row, amount }) => ({
          key: row.id,
          label: row.service,
          periodLabel: row.monthLabel,
          amount,
        })),
      }
    }),
  ].filter((option, index, options) => index === 0 || option.debt > 0 || !options.some((existingOption, existingIndex) => existingIndex < index && existingOption.value === option.value))

  function getExpenseSupplierBreakdownKey(row: PaymentPrototypeRow) {
    if (!row.expenseTypeId) return null
    if (row.supplierId) return `supplier:${row.supplierId}:${row.expenseTypeId}`
    if (row.staffMemberId) return `staff:${row.staffMemberId}:${row.expenseTypeId}`
    return null
  }

  async function loadExpenseSupplierBreakdown(row: PaymentPrototypeRow, append = false) {
    const key = getExpenseSupplierBreakdownKey(row)
    if (!key || !row.expenseTypeId || (!row.supplierId && !row.staffMemberId)) {
      return
    }

    const currentValue = expenseSupplierBreakdowns[key]?.value ?? null
    expenseSupplierBreakdownControllersRef.current.get(key)?.abort()
    const controller = new AbortController()
    expenseSupplierBreakdownControllersRef.current.set(key, controller)
    setExpenseSupplierBreakdowns((current) => ({
      ...current,
      [key]: {
        loading: true,
        value: append ? current[key]?.value ?? null : null,
        error: null,
      },
    }))

    try {
      const commonParams = {
        expenseTypeId: row.expenseTypeId,
        monthFrom: expenseWorksheetMonthFrom,
        monthTo: expenseWorksheetMonthTo,
        offset: append ? currentValue?.items.length ?? 0 : 0,
        limit: 25,
      }
      const breakdown = row.staffMemberId
        ? await financeClient.getExpenseWorksheetStaffBreakdown(auth.accessToken, {
            ...commonParams,
            staffMemberId: row.staffMemberId,
          }, controller.signal)
        : await financeClient.getExpenseWorksheetSupplierBreakdown(auth.accessToken, {
            ...commonParams,
            supplierId: row.supplierId!,
          }, controller.signal)
      if (controller.signal.aborted || expenseSupplierBreakdownControllersRef.current.get(key) !== controller) {
        return
      }

      setExpenseSupplierBreakdowns((current) => ({
        ...current,
        [key]: {
          loading: false,
          value: append && current[key]?.value
            ? { ...breakdown, items: [...current[key].value.items, ...breakdown.items], offset: 0 }
            : breakdown,
          error: null,
        },
      }))
    } catch (error) {
      if (controller.signal.aborted) {
        return
      }
      setExpenseSupplierBreakdowns((current) => ({
        ...current,
        [key]: {
          loading: false,
          value: append ? current[key]?.value ?? null : null,
          error: error instanceof Error ? error.message : 'Не удалось загрузить состав суммы.',
        },
      }))
    } finally {
      if (expenseSupplierBreakdownControllersRef.current.get(key) === controller) {
        expenseSupplierBreakdownControllersRef.current.delete(key)
      }
    }
  }

  function toggleExpenseSupplierBreakdown(row: PaymentPrototypeRow) {
    const key = getExpenseSupplierBreakdownKey(row)
    if (!key) {
      return
    }

    const opening = !expandedExpenseSupplierRows[key]
    setExpandedExpenseSupplierRows((current) => ({ ...current, [key]: opening }))
    if (opening && !expenseSupplierBreakdowns[key]?.value && !expenseSupplierBreakdowns[key]?.loading) {
      void loadExpenseSupplierBreakdown(row)
    }
  }

  function getExpenseBreakdownSourceLabel(source: string | null) {
    if (source === 'manual') return 'Ручное начисление'
    if (source === 'bank') return 'Банк'
    if (source === 'cash') return 'Касса'
    if (source === 'salary') return 'Оклад по ставке'
    if (source === 'bonus') return 'Премия'
    if (source === 'penalty') return 'Штраф'
    return source?.trim() || '—'
  }

  function getExpenseBreakdownEntryLabel(entryKind: string) {
    if (entryKind === 'payment') return 'Выплата'
    if (entryKind === 'salary') return 'Оклад'
    if (entryKind === 'bonus') return 'Премия'
    if (entryKind === 'penalty') return 'Штраф'
    return 'Начисление'
  }

  const expenseAccrualTotal = expenseRows.reduce((sum, row) => sum + (typeof row.cost === 'number' ? row.cost : 0), 0)
  const expenseOpeningDebtTotal = expenseRows.reduce((sum, row) => sum + row.openingDebt, 0)
  const expenseOpeningAdvanceTotal = expenseRows.reduce((sum, row) => sum + row.openingAdvance, 0)
  const expensePaidTotal = expenseRows.reduce((sum, row) => sum + (typeof row.paid === 'number' ? row.paid : 0), 0)
  const expenseClosingDebtTotal = expenseRows.reduce((sum, row) => sum + row.closingDebt, 0)
  const expenseClosingAdvanceTotal = expenseRows.reduce((sum, row) => sum + row.closingAdvance, 0)
  const expenseOpeningBalanceTotal = toSignedExpenseWorksheetBalance(expenseOpeningDebtTotal, expenseOpeningAdvanceTotal)
  const expenseClosingBalanceTotal = toSignedExpenseWorksheetBalance(expenseClosingDebtTotal, expenseClosingAdvanceTotal)
  const expenseDifferenceTotal = expenseRows.reduce((sum, row) => sum + (typeof row.difference === 'number' ? row.difference : 0), 0)
  const expenseCashAndBankTotal = calculateCashAndBankTotal(expenseBankAmount, expenseCashAmount)
  const isEditableExpenseWorksheetPeriod = expenseWorksheetMonthFrom === expenseWorksheetMonthTo
    && expenseWorksheetMonthTo >= getCurrentMonthInputValue()
  const expensePeriodLabel = expenseWorksheetMonthFrom === expenseWorksheetMonthTo
    ? new Intl.DateTimeFormat('ru-RU', { month: 'long', year: 'numeric', timeZone: 'UTC' })
        .format(new Date(`${expenseWorksheetMonthFrom}-01T00:00:00Z`))
        .replace(/\s+г\.$/u, '')
    : `${formatMonth(`${expenseWorksheetMonthFrom}-01`)} — ${formatMonth(`${expenseWorksheetMonthTo}-01`)}`
  const expenseWorksheetTableLabel = `Форма выплат за ${expensePeriodLabel}`
  const incomeWorksheetTableStyle = useMemo<CSSProperties>(() => ({
    width: `${incomeWorksheetColumnDefinitions.reduce((total, column) => total + incomeWorksheetColumnWidths[column.key], 0)}px`,
  }), [incomeWorksheetColumnWidths])
  const incomeWorksheetColumnResize = useColumnResize(incomeWorksheetColumnDefinitions, incomeWorksheetColumnWidths, setIncomeWorksheetColumnWidths)
  const showExpenseActions = isEditableExpenseWorksheetPeriod ||
    (canWritePayments && expenseWorksheetMonthFrom < expenseWorksheetMonthTo)
  const visibleExpenseWorksheetColumns = expenseWorksheetColumnDefinitions.filter((column) =>
    column.key === 'fund' ? isEditableExpenseWorksheetPeriod : column.key !== 'action' || showExpenseActions)
  const expenseWorksheetTableStyle = useMemo<CSSProperties>(() => ({
    width: `${visibleExpenseWorksheetColumns.reduce((total, column) => total + expenseWorksheetColumnWidths[column.key], 0)}px`,
  }), [expenseWorksheetColumnWidths, visibleExpenseWorksheetColumns])
  const expenseWorksheetColumnResize = useColumnResize(expenseWorksheetColumnDefinitions, expenseWorksheetColumnWidths, setExpenseWorksheetColumnWidths)

  useEffect(() => {
    saveIncomeWorksheetColumnWidths(incomeWorksheetColumnWidths)
  }, [incomeWorksheetColumnWidths])

  useEffect(() => {
    saveExpenseWorksheetColumnWidths(expenseWorksheetColumnWidths)
  }, [expenseWorksheetColumnWidths])

  return (
    <section className="payments-prototype" aria-label="Форма платежей">
      <div className="payments-prototype-heading">
        <div className="section-heading payments-prototype-section-heading">
          <div>
            <p className="eyebrow">{getFinancePanelLabel('section')}</p>
            <h2>{getFinancePanelLabel('title')}</h2>
          </div>
          {headingStatus ? <span>{headingStatus}</span> : null}
        </div>
      </div>
      {headingNotices}
      <div className="payments-prototype-commandbar">
        {activeTab === 'income' ? <div className="payments-prototype-topline">
          <div ref={garageSearchWrapRef} className="payments-prototype-search-wrap">
            <label className="payments-prototype-search">
            <Search size={18} aria-hidden="true" />
            <input
              aria-label="Поиск номера гаража или ФИО владельца"
              role="combobox"
              aria-expanded={shouldShowGarageResults}
              aria-controls={garageSearchListId}
              placeholder="Введите номер гаража или ФИО владельца"
              value={garageSearch}
              onFocus={() => setGarageSearchOpen(true)}
              onClick={() => setGarageSearchOpen(true)}
              onChange={(event) => {
                setGarageSearch(event.target.value)
                setGarageSearchOpen(true)
              }}
              onKeyDown={(event) => {
                if (event.key === 'Escape') {
                  event.preventDefault()
                  setGarageSearchOpen(false)
                  return
                }
                if (event.key === 'Enter') {
                  event.preventDefault()
                  selectFirstGarageResult()
                }
              }}
            />
            </label>
            {shouldShowGarageResults ? (
              <div className="payments-prototype-search-results" id={garageSearchListId} role="listbox" aria-label="Найденные гаражи" aria-busy={garageSearchLoading}>
              {garageSearchLoading && garageSearchResults.length === 0 ? <LoadingSkeleton className="payments-prototype-search-empty" label="Ищем гаражи..." rows={3} columns={2} /> : null}
              {garageSearchError ? <ForegroundDialogError><span className="payments-prototype-search-empty" role="alert">{garageSearchError}</span></ForegroundDialogError> : null}
              {garageSearchResults.length > 0 ? garageSearchResults.map((garage) => (
                <button
                  className="payments-prototype-search-option"
                  key={garage.id}
                  type="button"
                  role="option"
                  aria-label={`Открыть карточку: Гараж ${garage.number} ${garage.ownerName}`}
                  aria-selected={selectedGarageId === garage.id}
                  disabled={!paymentDisplaySettingsLoaded}
                  onClick={() => {
                    activateGarage(garage)
                    setGarageSearch('')
                    setGarageSearchOpen(false)
                  }}
                >
                  <span>
                    <strong>Гараж {garage.number}</strong>
                    <small>{garage.ownerName}</small>
                  </span>
                </button>
              )) : !garageSearchLoading && !garageSearchError ? <span className="payments-prototype-search-empty">Ничего не найдено</span> : null}
              </div>
            ) : null}
          </div>
        </div> : null}
        <div className="payments-prototype-toolbar">
          <div className="payments-prototype-tabs" role="tablist" aria-label="Разделы формы платежей">
            <button type="button" role="tab" aria-selected={activeTab === 'income'} className={activeTab === 'income' ? 'is-active' : undefined} onClick={() => setActiveTab('income')}>
              Поступления
            </button>
            <button type="button" role="tab" aria-selected={activeTab === 'expense'} className={activeTab === 'expense' ? 'is-active' : undefined} onClick={activateExpenseTab}>
              Выплаты
            </button>
          </div>
        </div>
      </div>
      {paymentError ? <FormError>{paymentError}</FormError> : null}
      {selectedGarage && activeTab === 'income' ? <AnnualAccrualHoldNotice years={garageWorksheetSummary?.heldAnnualYears ?? []} /> : null}
      {activeTab === 'income' && garageWorksheetLoadingId ? <TableLoadingState className="table-loading-state--compact" label="Загружаем поступления выбранного гаража" /> : null}

      {selectedGarage && activeTab === 'income' ? (
        <section className="payments-prototype-workspace-header" aria-label="Карточка выбранного гаража">
          <div className="payments-prototype-garage-overview" aria-label="Выбранный гараж">
            <section className="payments-prototype-garage-summary" aria-label="Параметры выбранного гаража">
              <section className="payments-prototype-summary-group" aria-label="Гараж">
                <Warehouse className="payments-prototype-summary-icon" size={32} aria-hidden="true" />
                <div className="payments-prototype-summary-content">
                  <h3>Гараж</h3>
                  <dl>
                    <div className="payments-prototype-summary-primary"><dt>№</dt><dd>{selectedGarage.number}</dd></div>
                    <div className="payments-prototype-summary-secondary"><dt>Люди</dt><dd>{selectedGarage.peopleCount}</dd><dt>Этажи</dt><dd>{selectedGarage.floorCount}</dd></div>
                  </dl>
                </div>
              </section>
              <section className="payments-prototype-summary-group" aria-label="Владелец">
                <UserRound className="payments-prototype-summary-icon" size={32} aria-hidden="true" />
                <div className="payments-prototype-summary-content">
                  <h3>Владелец</h3>
                  <dl>
                    <div className="payments-prototype-summary-primary"><dt>ФИО</dt><dd>{selectedGarage.ownerName}</dd></div>
                    <div className="payments-prototype-summary-secondary"><dt>Телефон</dt><dd>{selectedGarage.phone}</dd></div>
                  </dl>
                </div>
              </section>
              <section className="payments-prototype-summary-group payments-prototype-summary-group--finances" aria-label="Финансы">
                <Database className="payments-prototype-summary-icon" size={32} aria-hidden="true" />
                <div className="payments-prototype-summary-content">
                  <h3>Финансы</h3>
                  <dl>
                    <div className="payments-prototype-summary-primary">
                      <dt>{selectedGarageBalance?.label}</dt>
                      <dd className={selectedGarageBalance?.moneyClassName}>{formatPaymentMoney(selectedGarageBalance?.amount ?? 0)}</dd>
                    </div>
                    <div className="payments-prototype-summary-secondary">
                      <dt>Просроченная задолженность</dt>
                      <dd className={selectedGarage.overdueDebt > 0 ? 'money-expense' : undefined}>{formatPaymentMoney(selectedGarage.overdueDebt)}</dd>
                    </div>
                  </dl>
                </div>
              </section>
            </section>
          </div>
          <div className="payments-prototype-actions" aria-label="Действия с гаражом">
            <button className="secondary-button create-action-button payments-prototype-action-button" type="button" aria-label="Добавить начисление гаражу" onClick={openGarageAccrualDialog}>
              <FileText size={16} aria-hidden="true" />
              <span>Добавить начисление</span>
            </button>
            <button className="secondary-button create-action-button payments-prototype-action-button" type="button" onClick={openPenaltyAccrualDialog} disabled={!canWritePayments}>
              <Gavel size={16} aria-hidden="true" />
              <span>Начислить штраф/ Применить скидку</span>
            </button>
            <button className="secondary-button payments-prototype-action-button" type="button" onClick={openFullPaymentDialog} aria-busy={fullPaymentQuoteLoading} disabled={garageWorksheetLoadingId === selectedGarage.id || fullPaymentQuoteLoading}>
              {fullPaymentQuoteLoading ? <LoaderCircle className="financial-report-button__spinner" size={16} aria-hidden="true" /> : <WalletCards size={16} aria-hidden="true" />}
              <span>{fullPaymentQuoteLoading ? 'Рассчитываем оплату' : 'Полная оплата'}</span>
            </button>
            <button
              className="secondary-button payments-prototype-action-button"
              type="button"
              aria-controls={paymentHistoryId}
              aria-expanded={paymentHistoryOpen}
              onClick={togglePaymentHistory}
            >
              <History size={16} aria-hidden="true" />
              <span>{paymentHistoryOpen ? 'Скрыть историю' : 'История платежей'}</span>
            </button>
          </div>
          {selectedGarageBalance && selectedGarage.overdueDebt > 0 ? (
            <div className="payments-prototype-balance-explanation" role="note">
              <span>
                {selectedGarageBalance.overdueRelation === 'partly-overdue'
                  ? <>Общий долг составляет <strong>{formatPaymentMoney(Math.abs(selectedGarageBalance.amount))}</strong>, из него просрочено <strong>{formatPaymentMoney(selectedGarage.overdueDebt)}</strong>.</>
                  : selectedGarageBalance.overdueRelation === 'fully-overdue'
                    ? <>Весь общий долг <strong>{formatPaymentMoney(Math.abs(selectedGarageBalance.amount))}</strong> уже просрочен.</>
                    : <>{selectedGarageBalance.label} <strong>{formatPaymentMoney(selectedGarageBalance.amount)}</strong> и просрочка <strong>{formatPaymentMoney(selectedGarage.overdueDebt)}</strong> относятся к разным услугам.</>}
              </span>
              <button
                ref={overdueDebtDetailsTriggerRef}
                type="button"
                className="icon-button payments-prototype-overdue-trigger"
                aria-label="Открыть расшифровку просроченной задолженности"
                aria-controls={overdueDebtDetailsId}
                aria-expanded={overdueDebtDetailsOpen}
                title="Расшифровка просроченной задолженности"
                onClick={openOverdueDebtDetails}
              >
                <CircleAlert size={19} aria-hidden="true" />
              </button>
            </div>
          ) : null}
        </section>
      ) : null}

      {activeTab === 'income' ? !selectedGarage ? (
        loading ? <TableLoadingState label="Загружаем раздел платежей" /> : null
      ) : (
        <>
          {paymentHistoryOpen ? (
            <GaragePaymentHistoryDialog
              id={paymentHistoryId}
              garageNumber={selectedGarage.number}
              rows={historyRows}
              loading={garagePaymentHistoryLoadingId === selectedGarage.id}
              error={paymentHistoryError}
              canWritePayments={canWritePayments}
              nestedDialogOpen={Boolean(historyEdit || historyCancel)}
              onRetry={() => void loadGaragePaymentHistory(selectedGarage)}
              onClose={closePaymentHistory}
              onEdit={openHistoryEdit}
              onCancel={openHistoryCancel}
            />
          ) : null}

          {overdueDebtDetailsOpen && selectedGarage.overdueDebt > 0 ? (
            <GarageOverdueDebtDialog
              id={overdueDebtDetailsId}
              garageNumber={selectedGarage.number}
              details={overdueDebtDetails}
              loading={overdueDebtLoading}
              error={overdueDebtError}
              onRetry={() => setOverdueDebtRefresh((value) => value + 1)}
              onClose={closeOverdueDebtDetails}
            />
          ) : null}

          <div className="payments-prototype-sheet payments-prototype-sheet--income">
            <div className="payments-prototype-period-toolbar">
              <div className="payments-prototype-period-row">
                <label>
                  <span>Месяц с</span>
                  <LocalizedDatePicker ariaLabel="Месяц поступлений с" mode="month" value={incomeWorksheetMonthFrom} onChange={handleIncomeWorksheetMonthFromChange} />
                </label>
                <label>
                  <span>Месяц по</span>
                  <LocalizedDatePicker ariaLabel="Месяц поступлений по" mode="month" value={incomeWorksheetMonthTo} onChange={handleIncomeWorksheetMonthToChange} />
                </label>
                <ReportPeriodQuickSelect
                  mode="month"
                  valueFrom={incomeWorksheetMonthFrom}
                  valueTo={incomeWorksheetMonthTo}
                  onSelect={(range) => setIncomeWorksheetPeriod(range.monthFrom, range.monthTo)}
                />
              </div>
              {garageWorksheetSummary ? (
                <div className="payments-prototype-period-summary" aria-label="Итоги периода поступлений">
                  <div>
                    <span>Баланс на начало</span>
                    <strong className={openingBalanceTotal < 0 ? 'money-expense' : openingBalanceTotal > 0 ? 'money-income' : undefined}>{formatPaymentMoney(openingBalanceTotal)}</strong>
                  </div>
                  <div>
                    <span>Начислено</span>
                    <strong className={garageWorksheetSummary.accrualTotal < 0 ? 'money-expense' : garageWorksheetSummary.accrualTotal > 0 ? 'money-income' : undefined}>{formatPaymentMoney(garageWorksheetSummary.accrualTotal)}</strong>
                  </div>
                  <div>
                    <span>Внесено</span>
                    <strong className={garageWorksheetSummary.incomeTotal < 0 ? 'money-expense' : garageWorksheetSummary.incomeTotal > 0 ? 'money-income' : undefined}>{formatPaymentMoney(garageWorksheetSummary.incomeTotal)}</strong>
                  </div>
                  <div>
                    <span>Баланс на конец</span>
                    <strong className={closingBalanceTotal < 0 ? 'money-expense' : closingBalanceTotal > 0 ? 'money-income' : undefined}>{formatPaymentMoney(closingBalanceTotal)}</strong>
                  </div>
                </div>
              ) : null}
            </div>
            <div className="payments-prototype-table-scroll">
              <table className="payments-prototype-table payments-prototype-table--garage payments-prototype-table--resizable" aria-label={`Поступления гаража ${selectedGarage.number}`} style={incomeWorksheetTableStyle}>
                <colgroup>
                  {incomeWorksheetColumnDefinitions.map((column) => (
                    <col key={column.key} style={{ width: incomeWorksheetColumnWidths[column.key] }} />
                  ))}
                </colgroup>
                <thead>
                  <tr>
                    {incomeWorksheetColumnDefinitions.map((column) => (
                      <th scope="col" key={column.key} aria-label={column.label}>
                        <span>{column.label}</span>
                        <button
                          className="icon-button contractors-column-resizer"
                          type="button"
                          aria-label={`Изменить ширину столбца ${column.label}`}
                          onPointerDown={(event) => incomeWorksheetColumnResize.startResize(column.key, event)}
                          onPointerMove={incomeWorksheetColumnResize.continueResize}
                          onPointerUp={incomeWorksheetColumnResize.finishResize}
                          onPointerCancel={incomeWorksheetColumnResize.cancelResize}
                          onKeyDown={(event) => incomeWorksheetColumnResize.resizeWithKeyboard(column.key, event)}
                        />
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {garageRows.map((row) => (
                          <Fragment key={row.id}>
                          <tr tabIndex={canWritePayments ? 0 : undefined}
                            onContextMenu={(event) => {
                              if (!canWritePayments) return
                              event.preventDefault()
                              event.currentTarget.focus()
                              setAccrualActionTarget({ row, garageId: selectedGarage.id, x: event.clientX, y: event.clientY })
                            }}
                            onKeyDown={(event) => {
                              if (!canWritePayments || event.target !== event.currentTarget || !(event.key === 'ContextMenu' || (event.shiftKey && event.key === 'F10'))) return
                              event.preventDefault()
                              const rect = event.currentTarget.getBoundingClientRect()
                              setAccrualActionTarget({ row, garageId: selectedGarage.id, x: rect.left, y: rect.bottom })
                            }}>
                            <td className="payments-prototype-month-cell">{row.monthLabel}</td>
                            <td>
                              <span className="payments-prototype-service-name">{getGarageIncomeRowTitle(row)}</span>
                              {row.meterReplacementDescription ? <small className="payments-prototype-row-reason">{row.meterReplacementDescription}</small> : null}
                              {(row.discountAmount ?? 0) > 0 ? <small className="payments-prototype-row-reason">Зачтена скидка: {formatPaymentMoney(row.discountAmount ?? 0)}</small> : null}
                              {row.calculationIssue ? <small className="payments-prototype-row-reason">{getGarageIncomeCalculationIssue(row)}</small> : null}
                              {shouldShowAccrualReason(row, accrualReasonDisplayMode) ? <small className="payments-prototype-row-reason">Причина: {row.reason}</small> : null}
                            </td>
                            <td className={row.meterRequired && row.meter === null ? 'payments-prototype-required-cell' : undefined}>
                              {row.meterKind && canWritePayments && financeClient.savePaymentFormMeterReading && (
                                row.month === getCurrentMonthInputValue()
                                || hasPermission(auth, permissions.historicalMeterReadingsCorrect)
                              ) ? (
                                <div className="payments-prototype-meter-editor">
                                  <MeterReadingInput
                                    className="payments-prototype-meter-input"
                                    aria-label={`Показание ${row.service} ${row.monthLabel}`}
                                    aria-describedby={row.meterRequired && row.meter === null ? `required-meter-${row.id}` : undefined}
                                    aria-invalid={row.meterError || (row.meterRequired && row.meter === null) ? 'true' : undefined}
                                    title={row.meterRequired && row.meter === null ? 'Введите обязательное показание' : undefined}
                                    disabled={savingMeterRowId === row.id}
                                    value={row.meterDraft}
                                    onChange={(event) => handleMeterDraftChange(row.id, event.target.value)}
                                    onKeyDown={(event) => {
                                      if (event.key === 'Enter') {
                                        event.preventDefault()
                                        void commitGarageMeterReading(row)
                                      }
                                    }}
                                  />
                                  <button
                                    type="button"
                                    className="icon-button payments-prototype-meter-save"
                                    aria-label={savingMeterRowId === row.id ? `Сохраняется показание ${row.service} ${row.monthLabel}` : `Сохранить показание ${row.service} ${row.monthLabel}`}
                                    title={savingMeterRowId === row.id ? 'Сохраняется показание' : 'Сохранить показание'}
                                    disabled={savingMeterRowId === row.id}
                                    onClick={() => void commitGarageMeterReading(row)}
                                  >
                                    {savingMeterRowId === row.id
                                      ? <LoaderCircle className="payments-prototype-meter-spinner" size={14} aria-hidden="true" />
                                      : <Save size={14} aria-hidden="true" />}
                                  </button>
                                  {savingMeterRowId === row.id
                                    ? <span className="payments-prototype-meter-status" role="status" aria-live="polite">Сохраняем показание…</span>
                                    : row.meterError ? <ForegroundDialogError><span className="payments-prototype-meter-error" role="alert">{row.meterError}</span></ForegroundDialogError> : null}
                                </div>
                              ) : row.meter === null ? '' : row.meter.toLocaleString('ru-RU', { maximumFractionDigits: 3 })}
                              {row.meterRequired && row.meter === null ? (
                                <span className="payments-prototype-meter-required-hint" id={`required-meter-${row.id}`} role="tooltip">
                                  Введите обязательное показание
                                </span>
                              ) : null}
                            </td>
                            <td>{formatPaymentMoney(row.difference ?? '')}</td>
                            <td>
                              <div className="payments-prototype-payable">
                                {row.calculationDetails || row.accrued > 0 ? (
                                  <span className="field-help">
                                    <button
                                      type="button"
                                      className="icon-button payments-prototype-calculation-toggle"
                                      aria-label={`Показать расчёт суммы ${row.service} ${row.monthLabel}`}
                                      onClick={() => setCalculationDialogRow(row)}
                                    >
                                      <CircleHelp size={15} aria-hidden="true" />
                                    </button>
                                    <span className="field-help__tooltip payments-prototype-calculation-tooltip">
                                      {getAccrualCalculationSummary(
                                        row.calculationDetails,
                                        `Сохранённое начисление: ${formatPaymentMoney(row.accrued)}`,
                                      )}
                                    </span>
                                  </span>
                                ) : null}
                                <span className="payments-prototype-payable-amount">{formatPaymentMoney(row.accrued)}</span>
                              </div>
                            </td>
                            <td>
                              {row.debt > 0 ? <div className="payments-prototype-payment-editor">
                                <MoneyTextInput
                                  className="payments-prototype-payment-input"
                                  aria-label={`Платеж ${row.service} ${row.monthLabel}`}
                                  disabled={!canWritePayments || savingPaymentRowId === row.id || isFeePaymentClosed(row)}
                                  value={row.paymentDraft}
                                  onValueChange={(paymentDraft) => handlePaymentDraftChange(row.id, paymentDraft)}
                                  onBlur={() => formatPaymentDraft(row.id)}
                                  onKeyDown={(event) => {
                                    if (event.key === 'Enter') {
                                      event.preventDefault()
                                      void commitGaragePayment(row)
                                    }
                                  }}
                                />
                                <button
                                  type="button"
                                  className="icon-button payments-prototype-payment-save"
                                  aria-label={savingPaymentRowId === row.id ? `Сохраняется платеж ${row.service} ${row.monthLabel}` : `Сохранить платеж ${row.service} ${row.monthLabel}`}
                                  title={savingPaymentRowId === row.id ? 'Сохраняется платёж' : 'Сохранить платёж'}
                                  disabled={savingPaymentRowId === row.id || isFeePaymentClosed(row) || !Number.isFinite(parsePaymentMoney(row.paymentDraft)) || parsePaymentMoney(row.paymentDraft) <= 0}
                                  onClick={() => void commitGaragePayment(row)}
                                >
                                  {savingPaymentRowId === row.id
                                    ? <LoaderCircle className="payments-prototype-meter-spinner" size={14} aria-hidden="true" />
                                    : <Save size={14} aria-hidden="true" />}
                                </button>
                                {savingPaymentRowId === row.id
                                  ? <span className="payments-prototype-payment-status" role="status" aria-live="polite">Сохраняем платёж…</span>
                                  : null}
                              </div> : <span className="payments-prototype-payment-complete">—</span>}
                            </td>
                            <td>{formatPaymentMoney(row.paid)}</td>
                            {(() => {
                              const balance = toSignedGarageSplitBalance(row.debt, row.advance)
                              return <td className={balance < 0 ? 'money-expense' : balance > 0 ? 'money-income' : undefined}>{formatPaymentMoney(balance)}</td>
                            })()}
                          </tr>
                          </Fragment>
                  ))}
                  {garageRows.length === 0 ? (
                    <tr>
                      <td colSpan={8}>{garageWorksheetLoadingId === selectedGarage.id ? <TableLoadingState label="Загружаем начисления и поступления" /> : 'Начислений и поступлений за выбранный период пока нет.'}</td>
                    </tr>
                  ) : null}
                </tbody>
                <tfoot>
                  <tr className="payments-prototype-total-row">
                    <td colSpan={3} className="payments-prototype-visible-count">Показано {garageRows.length} из {garageRows.length} записей</td>
                    <th scope="row">Итого:</th>
                    <td>{formatPaymentMoney(paymentTotal)}</td>
                    <td />
                    <td>{formatPaymentMoney(paidTotal)}</td>
                    <td className={closingBalanceTotal < 0 ? 'money-expense' : closingBalanceTotal > 0 ? 'money-income' : undefined}>{formatPaymentMoney(closingBalanceTotal)}</td>
                  </tr>
                </tfoot>
              </table>
            </div>
          </div>
        </>
      ) : (
        <>
          <div className="payments-prototype-actions payments-prototype-actions--sheet">
            <button className="secondary-button create-action-button" type="button" aria-label="Добавить начисление" onClick={(event) => openSupplierAccrualDialog(event)}>
              <FileText size={16} aria-hidden="true" />
              <span className="payments-action-label" data-compact-label="Начисление">Добавить начисление</span>
            </button>
            <button className="secondary-button create-action-button" type="button" aria-label="Добавить выплату" disabled={!canWritePayments} onClick={(event) => openExpenseDialog(event, { expensePaymentSource: 'cash' })}>
              <WalletCards size={16} aria-hidden="true" />
              <span className="payments-action-label" data-compact-label="Выплата">Добавить выплату</span>
            </button>
            <button className="secondary-button create-action-button" type="button" aria-label="Оплатить все" disabled={!canWritePayments || !isEditableExpenseWorksheetPeriod || expenseWorksheetLoading} title="Оплата задолженности за один текущий или будущий месяц" onClick={(event) => { event.currentTarget.focus(); setExpenseBatchDialogOpen(true) }}>
              <WalletCards size={16} aria-hidden="true" />
              <span className="payments-action-label">Оплатить все</span>
            </button>
            <button className="secondary-button create-action-button" type="button" aria-label="Выплатить оклад" disabled={!canWritePayments} onClick={(event) => openStaffPaymentDialog(event)}>
              <UserRound size={16} aria-hidden="true" />
              <span className="payments-action-label" data-compact-label="Оклад">Выплатить оклад</span>
            </button>
            <button className="secondary-button create-action-button" type="button" aria-label="Начислить премию" disabled={!canWritePayments} onClick={(event) => openStaffSalaryAdjustmentDialog(event, 'bonus')}>
              <UserRound size={16} aria-hidden="true" />
              <span className="payments-action-label" data-compact-label="Премия">Начислить премию</span>
            </button>
            <button className="secondary-button create-action-button" type="button" aria-label="Начислить штраф" disabled={!canWritePayments} onClick={(event) => openStaffSalaryAdjustmentDialog(event, 'penalty')}>
              <Gavel size={16} aria-hidden="true" />
              <span className="payments-action-label" data-compact-label="Штраф">Начислить штраф</span>
            </button>
          </div>

          <div className="payments-prototype-sheet">
            <div className="payments-prototype-period-row">
              <label>
                <span>Месяц с</span>
                <LocalizedDatePicker
                  ariaLabel="Месяц выплат с"
                  mode="month"
                  value={expenseWorksheetMonthFrom}
                  onChange={handleExpenseWorksheetMonthFromChange}
                />
              </label>
              <label>
                <span>Месяц по</span>
                <LocalizedDatePicker
                  ariaLabel="Месяц выплат по"
                  mode="month"
                  value={expenseWorksheetMonthTo}
                  onChange={handleExpenseWorksheetMonthToChange}
                />
              </label>
              <ReportPeriodQuickSelect
                mode="month"
                valueFrom={expenseWorksheetMonthFrom}
                valueTo={expenseWorksheetMonthTo}
                onSelect={({ monthFrom, monthTo }) => {
                  setExpenseWorksheetMonthFrom(monthFrom)
                  setExpenseWorksheetMonthTo(monthTo)
                }}
              />
            </div>
            <div className="payments-prototype-table-scroll">
              <table className="payments-prototype-table payments-prototype-table--resizable" aria-label={expenseWorksheetTableLabel} style={expenseWorksheetTableStyle}>
                <colgroup>
                  {visibleExpenseWorksheetColumns.map((column) => (
                    <col key={column.key} style={{ width: expenseWorksheetColumnWidths[column.key] }} />
                  ))}
                </colgroup>
                <thead>
                  <tr>
                    {visibleExpenseWorksheetColumns.map((column) => (
                      <th scope="col" key={column.key} aria-label={column.label}>
                        <span>{column.label}</span>
                        <button
                          className="icon-button contractors-column-resizer"
                          type="button"
                          aria-label={`Изменить ширину столбца ${column.label}`}
                          onPointerDown={(event) => expenseWorksheetColumnResize.startResize(column.key, event)}
                          onPointerMove={expenseWorksheetColumnResize.continueResize}
                          onPointerUp={expenseWorksheetColumnResize.finishResize}
                          onPointerCancel={expenseWorksheetColumnResize.cancelResize}
                          onKeyDown={(event) => expenseWorksheetColumnResize.resizeWithKeyboard(column.key, event)}
                        />
                      </th>
                    ))}
                  </tr>
                </thead>
                <tbody>
                  {expenseRows.map((row, index) => {
                    const supplier = row.counterparty ?? ''
                    const isStaffPaymentRow = row.rowKind === 'staff'
                    const openingBalance = toSignedExpenseWorksheetBalance(row.openingDebt, row.openingAdvance)
                    const closingBalance = toSignedExpenseWorksheetBalance(row.closingDebt, row.closingAdvance)
                    const breakdownKey = getExpenseSupplierBreakdownKey(row)
                    const breakdownExpanded = breakdownKey ? Boolean(expandedExpenseSupplierRows[breakdownKey]) : false
                    const breakdownState = breakdownKey ? expenseSupplierBreakdowns[breakdownKey] : undefined
                    const breakdownId = breakdownKey ? `expense-breakdown-${breakdownKey.replace(/[^a-zA-Z0-9_-]/g, '-')}` : undefined
                    return (
                      <Fragment key={`${row.item}-${row.supplierId ?? row.staffMemberId ?? index}`}>
                      <tr
                        className={canOpenPayoutContextMenu(row) ? 'finance-table-row--interactive' : undefined}
                        tabIndex={canOpenPayoutContextMenu(row) ? 0 : undefined}
                        onContextMenu={canOpenPayoutContextMenu(row) ? (event) => openPayoutContextMenu(event, row) : undefined}
                        onKeyDown={canOpenPayoutContextMenu(row) ? (event) => openPayoutContextMenuFromKeyboard(event, row) : undefined}
                        onDoubleClick={canOpenPayoutContextMenu(row) ? (event) => {
                          if (!isInteractiveTableRowTarget(event.target)) void editPayoutTarget(row, undefined, event.currentTarget)
                        } : undefined}
                      >
                        <td>
                          {breakdownKey ? (
                            <div className="payments-prototype-supplier-cell">
                              <button
                                className="icon-button payments-prototype-expand-button"
                                type="button"
                                aria-expanded={breakdownExpanded}
                                aria-controls={breakdownId}
                                aria-label={`${breakdownExpanded ? 'Скрыть' : 'Показать'} состав суммы: ${supplier}, ${row.item}`}
                                onClick={() => toggleExpenseSupplierBreakdown(row)}
                              >
                                {breakdownExpanded ? <ChevronDown aria-hidden="true" /> : <ChevronRight aria-hidden="true" />}
                              </button>
                              <span>{supplier}</span>
                            </div>
                          ) : supplier}
                        </td>
                        <td>
                          <span>{row.item}</span>
                          {row.rowKind === 'supplier' && row.expenseFundName ? (
                            <small className="payments-prototype-cell-note">Фонд: {row.expenseFundName}</small>
                          ) : null}
                          {row.rowKind === 'episodic' ? (
                            <small className="payments-prototype-cell-note">Эпизодическая выплата из кассы</small>
                          ) : null}
                          {isStaffPaymentRow && ((row.bonus ?? 0) > 0 || (row.penalty ?? 0) > 0) ? (
                            <small className="payments-prototype-cell-note">
                              Оклад {formatPaymentMoney(row.baseAccrual ?? row.cost)}
                              {(row.bonus ?? 0) > 0 ? ` · премия ${formatPaymentMoney(row.bonus ?? 0)}` : ''}
                              {(row.penalty ?? 0) > 0 ? ` · штраф ${formatPaymentMoney(row.penalty ?? 0)}` : ''}
                            </small>
                          ) : null}
                        </td>
                        <td>{formatPaymentMoney(openingBalance)}</td>
                        <td>{formatPaymentMoney(row.cost)}</td>
                        <td>{formatPaymentMoney(row.paid)}</td>
                        <td>{formatPaymentMoney(closingBalance)}</td>
                        {isEditableExpenseWorksheetPeriod ? (
                          <td className={typeof row.difference === 'number' && row.difference < 0 ? 'money-expense' : typeof row.difference === 'number' && row.difference > 0 ? 'money-income' : undefined}>
                            {formatPaymentMoney(row.difference)}
                          </td>
                        ) : null}
                        {showExpenseActions ? (
                          <td>
                            {row.action && canWritePayments ? (
                              <button className="link-button" type="button" disabled={openingExpenseQuickPayment} onClick={(event) => void openExpenseQuickPayment(event, row, index)} aria-label={isStaffPaymentRow ? 'Оплатить сотрудника ' + supplier : 'Оплатить ' + row.item}>
                                Оплатить
                              </button>
                            ) : null}
                          </td>
                        ) : null}
                      </tr>
                      {breakdownExpanded && breakdownId ? (
                        <tr className="payments-prototype-breakdown-row">
                          <td colSpan={visibleExpenseWorksheetColumns.length}>
                            <section id={breakdownId} className="payments-prototype-breakdown" aria-label={`Состав суммы: ${supplier}, ${row.item}`}>
                              {breakdownState?.value ? (
                                <div className="payments-prototype-breakdown-summary">
                                  {'staffMemberId' in breakdownState.value ? (
                                    <>
                                      <span>Оклад: <strong>{formatPaymentMoney(breakdownState.value.baseAccrualTotal)}</strong></span>
                                      <span>Премии: <strong>{formatPaymentMoney(breakdownState.value.bonusTotal)}</strong></span>
                                      <span>Штрафы: <strong>{formatPaymentMoney(breakdownState.value.penaltyTotal)}</strong></span>
                                    </>
                                  ) : null}
                                  <span>Начислено: <strong>{formatPaymentMoney(breakdownState.value.accrualTotal)}</strong></span>
                                  <span>Оплачено: <strong>{formatPaymentMoney(breakdownState.value.expenseTotal)}</strong></span>
                                  <span>Операций: <strong>{breakdownState.value.totalCount}</strong></span>
                                </div>
                              ) : null}
                              {breakdownState?.error ? (
                                <AsyncErrorState
                                  message={breakdownState.error}
                                  onRetry={() => void loadExpenseSupplierBreakdown(row, Boolean(breakdownState.value))}
                                  retrying={breakdownState.loading}
                                />
                              ) : null}
                              {breakdownState?.loading && !breakdownState.value ? (
                                <TableLoadingState className="table-loading-state--compact" label={`Загружаем состав суммы: ${supplier}, ${row.item}`} rows={2} columns={5} />
                              ) : null}
                              {breakdownState?.value && breakdownState.value.items.length === 0 ? (
                                <StatusMessage>За выбранный период отдельных начислений и выплат нет.</StatusMessage>
                              ) : null}
                              {breakdownState?.value && breakdownState.value.items.length > 0 ? (
                                <div className="payments-prototype-breakdown-table-scroll">
                                  <table className="payments-prototype-breakdown-table" aria-label={`Операции: ${supplier}, ${row.item}`}>
                                    <thead>
                                      <tr>
                                        <th scope="col">Операция</th>
                                        <th scope="col">Месяц</th>
                                        <th scope="col">Дата</th>
                                        <th scope="col">Основание</th>
                                        <th scope="col">Комментарий</th>
                                        <th scope="col">Сумма</th>
                                      </tr>
                                    </thead>
                                    <tbody>
                                      {breakdownState.value.items.map((item) => (
                                        <tr
                                          className={item.isCanceled ? 'is-canceled' : canOpenPayoutContextMenu(row, item) ? 'finance-table-row--interactive' : undefined}
                                          key={`${item.entryKind}-${item.id}`}
                                          tabIndex={canOpenPayoutContextMenu(row, item) ? 0 : undefined}
                                          onContextMenu={canOpenPayoutContextMenu(row, item) ? (event) => openPayoutContextMenu(event, row, item) : undefined}
                                          onKeyDown={canOpenPayoutContextMenu(row, item) ? (event) => openPayoutContextMenuFromKeyboard(event, row, item) : undefined}
                                          onDoubleClick={canOpenPayoutContextMenu(row, item) ? (event) => {
                                            if (!isInteractiveTableRowTarget(event.target)) void editPayoutTarget(row, item, event.currentTarget)
                                          } : undefined}
                                        >
                                          <td>{getExpenseBreakdownEntryLabel(item.entryKind)}</td>
                                          <td>{formatMonth(item.accountingMonth)}</td>
                                          <td>{item.operationDate ? formatDateOnly(item.operationDate) : '—'}</td>
                                          <td>{item.documentNumber?.trim() || getExpenseBreakdownSourceLabel(item.source ?? item.entryKind)}</td>
                                          <td>
                                            {item.comment?.trim() || '—'}
                                            {item.isCanceled ? <small className="payments-prototype-cell-note">Отменено{item.cancellationReason ? `: ${item.cancellationReason}` : ''}</small> : null}
                                          </td>
                                          <td className={item.entryKind === 'payment' ? 'money-income' : item.entryKind === 'penalty' ? 'money-expense' : undefined}>{formatPaymentMoney(item.amount)}</td>
                                        </tr>
                                      ))}
                                    </tbody>
                                  </table>
                                  {breakdownState.value.items.length < breakdownState.value.totalCount ? (
                                    <button
                                      className="ghost-button payments-prototype-breakdown-more"
                                      type="button"
                                      disabled={breakdownState.loading}
                                      onClick={() => void loadExpenseSupplierBreakdown(row, true)}
                                    >
                                      {breakdownState.loading ? 'Загружаем…' : 'Показать ещё'}
                                    </button>
                                  ) : null}
                                </div>
                              ) : null}
                            </section>
                          </td>
                        </tr>
                      ) : null}
                      </Fragment>
                    )
                  })}
                  {expenseRows.length === 0 ? (
                    <tr>
                      <td colSpan={visibleExpenseWorksheetColumns.length}>{expenseWorksheetLoading ? <TableLoadingState label="Загружаем форму выплат" /> : 'Начислений и выплат за выбранный период пока нет.'}</td>
                    </tr>
                  ) : null}
                  <tr className="payments-prototype-total-row">
                    <td>ИТОГО</td>
                    <td />
                    <td>{formatPaymentMoney(expenseOpeningBalanceTotal)}</td>
                    <td>{formatPaymentMoney(expenseAccrualTotal)}</td>
                    <td>{formatPaymentMoney(expensePaidTotal)}</td>
                    <td>{formatPaymentMoney(expenseClosingBalanceTotal)}</td>
                    {isEditableExpenseWorksheetPeriod ? (
                      <>
                        <td className={expenseDifferenceTotal < 0 ? 'money-expense' : expenseDifferenceTotal > 0 ? 'money-income' : undefined}>
                          {formatPaymentMoney(expenseDifferenceTotal)}
                        </td>
                      </>
                    ) : null}
                    {showExpenseActions ? <td /> : null}
                  </tr>
                </tbody>
              </table>
            </div>
          </div>

          <div className="payments-prototype-footer" aria-label="Итоги кассы и банка">
            <div>
              <span>Касса</span>
              <strong>{formatPaymentMoney(expenseCashAmount)}</strong>
            </div>
            <div>
              <span>Сумма в банке</span>
              <strong>{formatPaymentMoney(expenseBankAmount)}</strong>
            </div>
            <div>
              <span>Касса + банк</span>
              <strong>{formatPaymentMoney(expenseCashAndBankTotal)}</strong>
            </div>
            <button className="secondary-button" type="button" onClick={(event) => openDialogFromButton(event, 'bank')}>
              Сдать кассу в банк
            </button>
          </div>
        </>
      )}
      {expenseBatchDialogOpen !== null ? <Suspense fallback={<LoadingSkeleton label="Открываем общую выплату" rows={5} columns={4} />}>
        <ExpenseBatchPaymentDialog key={auth.user.id} accessToken={auth.accessToken} open={expenseBatchDialogOpen} accountingMonth={`${expenseWorksheetMonthTo}-01`} canPay={canWritePayments} onClose={() => setExpenseBatchDialogOpen(false)} onPaid={() => refreshExpenseWorksheetAfterSave(`${expenseWorksheetMonthTo}-01`)} />
      </Suspense> : null}
      {payoutContextMenu ? (
        <div
          className="context-menu"
          style={{ left: payoutContextMenu.x, top: payoutContextMenu.y }}
          role="menu"
          aria-label={`${(payoutContextMenu.item?.entryKind === 'accrual' || payoutContextMenu.item?.entryKind === 'salary') ? 'Действия начисления' : 'Действия выплаты'} ${payoutContextMenu.row.counterparty ?? payoutContextMenu.row.item}`}
          onClick={(event) => event.stopPropagation()}
          onKeyDown={handleMenuArrowNavigation}
          onBlur={(event) => { if (!event.currentTarget.contains(event.relatedTarget)) setPayoutContextMenu(null) }}
        >
          <div className="context-menu-group" role="group">
            {payoutEditEnabled ? (
              <button ref={payoutContextMenuFirstItemRef} type="button" role="menuitem" disabled={payoutActionSaving || staffSalaryAdjustmentActionSaving} onClick={() => void editPayoutContextTarget()}>
                <Pencil size={15} aria-hidden="true" />
                <span>Редактировать</span>
              </button>
            ) : null}
            {payoutDeleteEnabled && payoutContextMenu.item?.entryKind !== 'accrual' && payoutContextMenu.item?.entryKind !== 'salary' ? (
              <button ref={!payoutEditEnabled ? payoutContextMenuFirstItemRef : undefined} className="context-menu-danger" type="button" role="menuitem" disabled={payoutActionSaving || staffSalaryAdjustmentActionSaving} onClick={deletePayoutContextTarget}>
                <Trash2 size={15} aria-hidden="true" />
                <span>Удалить</span>
              </button>
            ) : null}
          </div>
        </div>
      ) : null}
      {calculationDialogRow ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => setCalculationDialogRow(null)}>
          <section
            ref={calculationDialogRef}
            className="detail-dialog payments-prototype-calculation-dialog"
            role="dialog"
            aria-modal="true"
            aria-label={`Расчёт суммы: ${calculationDialogRow.service}, ${calculationDialogRow.monthLabel}`}
            onMouseDown={(event) => event.stopPropagation()}
          >
            <div className="detail-dialog-header">
              <h3>Расчёт суммы: {calculationDialogRow.service}, {calculationDialogRow.monthLabel}</h3>
              <button ref={calculationDialogInitialFocusRef} className="icon-button" type="button" aria-label="Закрыть расчёт суммы" onClick={() => setCalculationDialogRow(null)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            {calculationDialogRow.calculationDetails ? (
              <div className="payments-prototype-calculation">
                <div className="payments-prototype-calculation-heading">
                  <strong>Как рассчитано {formatPaymentMoney(calculationDialogRow.calculationDetails.totalAmount)}</strong>
                  {calculationDialogRow.calculationDetails.requiresMeter ? (
                    <span>Показания: {calculationDialogRow.calculationDetails.previousMeterValue?.toLocaleString('ru-RU') ?? '—'} → {calculationDialogRow.calculationDetails.currentMeterValue?.toLocaleString('ru-RU') ?? '—'}; расход {calculationDialogRow.calculationDetails.meterConsumption?.toLocaleString('ru-RU') ?? '—'}</span>
                  ) : null}
                </div>
                {calculationDialogRow.calculationDetails.rateAveragingRule ? <p>{calculationDialogRow.calculationDetails.rateAveragingRule}</p> : null}
                {calculationDialogRow.calculationDetails.monthlyCalculationFormula ? <p>{calculationDialogRow.calculationDetails.monthlyCalculationFormula}</p> : null}
                {calculationDialogRow.calculationDetails.volumeAllocationRule ? <p>{calculationDialogRow.calculationDetails.volumeAllocationRule}</p> : null}
                <div className="payments-prototype-calculation-lines">
                  {calculationDialogRow.calculationDetails.lines.map((line, lineIndex) => (
                  <div className="payments-prototype-calculation-line" key={`${line.effectiveFrom}-${line.effectiveTo}-${lineIndex}`}>
                    <span>{formatDateOnly(line.effectiveFrom)}–{formatDateOnly(line.effectiveTo)}</span>
                    <span>{line.calculationMode === 'fixed' ? 'Фиксированный' : line.calculationMode === 'people' ? 'По количеству людей' : line.calculationMode === 'metered' ? 'По счётчику' : line.calculationMode === 'metered_tiered' ? 'По счётчику, пороги' : 'Без тарифа'}</span>
                    <span>{line.formula}</span>
                    {line.tiers.length > 0 ? (
                      <ul>
                        {line.tiers.map((tier, tierIndex) => (
                          <li key={`${tier.from}-${tier.to ?? 'max'}-${tierIndex}`}>
                            {tier.from.toLocaleString('ru-RU')}–{tier.to?.toLocaleString('ru-RU') ?? 'без верхней границы'} {line.unitName}: расчётный объём с учётом дней {tier.quantity.toLocaleString('ru-RU')}, ставка {formatPaymentMoney(tier.rate)}, начислено {formatPaymentMoney(tier.amount)}
                          </li>
                        ))}
                      </ul>
                    ) : null}
                  </div>
                  ))}
                </div>
              </div>
            ) : (
              <div className="payments-prototype-calculation payments-prototype-calculation--historical" role="note">
                <div className="payments-prototype-calculation-heading">
                  <strong>Сумма сохранённого начисления: {formatPaymentMoney(calculationDialogRow.payable)}</strong>
                  {calculationDialogRow.difference !== null ? <span>Зафиксированный расход: {calculationDialogRow.difference.toLocaleString('ru-RU')}</span> : null}
                </div>
                <p>Для этой ранее созданной записи подробная тарифная формула не сохранялась. Сумма показана без пересчёта и не изменяет начисление, оплату или задолженность.</p>
              </div>
            )}
          </section>
        </div>
      ) : null}
      {historicalMeterReadingSave ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => {
          if (savingMeterRowId !== historicalMeterReadingSave.row.id) setHistoricalMeterReadingSave(null)
        }}>
          <section
            ref={historicalMeterReadingDialogRef}
            className="detail-dialog compact-dialog"
            role="dialog"
            aria-modal="true"
            aria-label={`Сохранить показание ${historicalMeterReadingSave.row.service} за ${historicalMeterReadingSave.row.monthLabel}`}
            onMouseDown={(event) => event.stopPropagation()}
          >
            <div className="detail-dialog-header">
              <h3>Показание вне текущего месяца</h3>
              <button
                className="icon-button"
                type="button"
                aria-label="Закрыть ввод причины показания"
                disabled={savingMeterRowId === historicalMeterReadingSave.row.id}
                onClick={() => setHistoricalMeterReadingSave(null)}
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <div className="dialog-body">
              <p className="form-hint">
                Показание за {historicalMeterReadingSave.row.monthLabel} изменит расчёт начисления; внесённые оплаты сохранятся. Система автоматически сохранит это действие в истории изменений.
              </p>
              {historicalMeterReadingSave.error ? <FormError>{historicalMeterReadingSave.error}</FormError> : null}
            </div>
            <div className="detail-dialog-actions">
              <button
                className="ghost-button"
                type="button"
                disabled={savingMeterRowId === historicalMeterReadingSave.row.id}
                onClick={() => setHistoricalMeterReadingSave(null)}
              >
                Отмена
              </button>
              <button
                className="secondary-button"
                type="button"
                disabled={savingMeterRowId === historicalMeterReadingSave.row.id}
                onClick={() => void confirmHistoricalMeterReadingSave()}
              >
                <Save size={16} aria-hidden="true" />
                {savingMeterRowId === historicalMeterReadingSave.row.id ? 'Сохраняем…' : 'Сохранить показание'}
              </button>
            </div>
          </section>
        </div>
      ) : null}
      {fullPaymentDialogOpen ? (
        <FullPaymentPrototypeDialog
          periodOptions={fullPaymentPeriodOptions}
          onClose={closeFullPaymentDialog}
          onSubmit={commitFullGaragePayment}
        />
      ) : null}
      {accrualActionTarget ? <GarageAccrualActions target={accrualActionTarget} accessToken={auth.accessToken} financeClient={financeClient} canWrite={canWritePayments} onClose={() => setAccrualActionTarget(null)} onEdit={onEditGarageAccrual} onCancel={onCancelGarageAccrual} /> : null}
      {garageAccrualDialogOpen ? (
        <GarageAccrualPrototypeDialog
          irregularPayments={irregularPayments.filter((payment) => payment.isActive && !payment.isArchived)}
          onClose={closeGarageAccrualDialog}
          onSubmit={commitGarageAccrual}
        />
      ) : null}
      {expenseDialogPreset ? (
        <NewExpensePrototypeDialog
          availableAmounts={[
            expenseBankAmount + (expenseDialogPreset.record?.expensePaymentSource === 'bank' ? expenseDialogPreset.record.amount : 0),
            expenseCashAmount + (expenseDialogPreset.record?.expensePaymentSource === 'cash' ? expenseDialogPreset.record.amount : 0),
          ]}
          expenseTypes={expenseTypes.filter((expenseType) => !expenseType.isArchived)}
          fundsClient={fundsClient}
          accessToken={auth.accessToken}
          preset={expenseDialogPreset}
          suppliers={suppliers.filter((supplier) => !supplier.isArchived)}
          loadSupplierServices={dictionaryClient.getSupplierServices}
          onClose={closeExpenseDialog}
          onSubmit={commitExpensePayment}
        />
      ) : null}
      {staffPaymentDialogPreset ? (
        <StaffPaymentPrototypeDialog
          availableCashAmount={expenseCashAmount}
          availableBankAmount={expenseBankAmount}
          preset={staffPaymentDialogPreset}
          staffMembers={staffMembers.filter((staffMember) => !staffMember.isArchived)}
          onClose={closeStaffPaymentDialog}
          onSubmit={commitStaffPayment}
        />
      ) : null}
      {supplierAccrualDialogPreset ? (
        <NewAccrualPrototypeDialog
          accessToken={auth.accessToken}
          loadSupplierServices={dictionaryClient.getSupplierServices}
          expenseTypes={expenseTypes.filter((expenseType) => !expenseType.isArchived)}
          preset={supplierAccrualDialogPreset}
          suppliers={suppliers.filter((supplier) => !supplier.isArchived)}
          onClose={closeSupplierAccrualDialog}
          onSubmit={commitSupplierAccrual}
        />
      ) : null}
      {historyEdit ? (
        <GaragePaymentHistoryEditDialog
          state={historyEdit}
          saving={historyActionSaving}
          onChange={(patch) => setHistoryEdit((value) => value
            ? { ...value, ...patch, error: 'error' in patch ? patch.error ?? null : null }
            : value)}
          onClose={closeHistoryEditDialog}
          onSubmit={saveHistoryEdit}
        />
      ) : null}
      {historyCancel ? (
        <GaragePaymentHistoryCancelDialog
          state={historyCancel}
          saving={historyActionSaving}
          required={actionCommentsRequired}
          onChange={(patch) => setHistoryCancel((value) => value ? { ...value, ...patch, error: null } : value)}
          onClose={closeHistoryCancelDialog}
          onConfirm={confirmHistoryCancel}
        />
      ) : null}
      {salaryAccrualEdit ? (
        <StaffSalaryAccrualEditDialog
          name={salaryAccrualEdit.name}
          month={salaryAccrualEdit.month}
          amount={salaryAccrualEdit.amount}
          onClose={() => {
            setSalaryAccrualEdit(null)
            restoreFocusAfterClose(salaryAccrualTriggerRef)
          }}
          onSave={async (amount, reason) => {
            await financeClient.updateStaffSalaryAccrual(auth.accessToken, salaryAccrualEdit.staffMemberId, {
              accountingMonth: salaryAccrualEdit.month,
              amount,
              expectedAmount: salaryAccrualEdit.amount,
              reason,
            })
            refreshExpenseWorksheetAfterSave(salaryAccrualEdit.month)
          }}
        />
      ) : null}
      {staffSalaryAdjustmentDialogPreset ? (
        <StaffSalaryAdjustmentPrototypeDialog
          preset={staffSalaryAdjustmentDialogPreset}
          staffMembers={staffMembers.filter((staffMember) => !staffMember.isArchived)}
          onClose={closeStaffSalaryAdjustmentDialog}
          onSubmit={commitStaffSalaryAdjustment}
        />
      ) : null}
      {staffSalaryAdjustmentCancel ? (
        <StaffSalaryAdjustmentCancelDialog
          state={staffSalaryAdjustmentCancel}
          saving={staffSalaryAdjustmentActionSaving}
          required={actionCommentsRequired}
          onChange={(reason) => setStaffSalaryAdjustmentCancel((current) => current ? { ...current, reason, error: null } : current)}
          onClose={closeStaffSalaryAdjustmentCancel}
          onConfirm={confirmStaffSalaryAdjustmentCancel}
        />
      ) : null}
      {payoutCancel ? (
        <PayoutOperationCancelDialog
          state={payoutCancel}
          saving={payoutActionSaving}
          required={actionCommentsRequired}
          onChange={(reason) => setPayoutCancel((current) => current ? { ...current, reason, error: null } : current)}
          onClose={() => {
            if (payoutActionSaving) return
            setPayoutCancel(null)
            restoreFocusAfterClose(payoutCancelTriggerRef)
          }}
          onConfirm={() => void confirmPayoutCancel()}
        />
      ) : null}
      {penaltyAccrualDialogOpen ? (
        <PenaltyAccrualPrototypeDialog
          onClose={closePenaltyAccrualDialog}
          onSubmit={commitPenaltyAccrual}
        />
      ) : null}
      {earlyElectricityPaymentConfirmation ? (
        <EarlyElectricityPaymentConfirmationDialog
          state={earlyElectricityPaymentConfirmation}
          onClose={closeEarlyElectricityPaymentConfirmation}
          onConfirm={() => confirmEarlyElectricityPayment(earlyElectricityPaymentConfirmation)}
        />
      ) : null}
    </section>
  )
}

function EarlyElectricityPaymentConfirmationDialog({
  state,
  onClose,
  onConfirm,
}: {
  state: EarlyElectricityPaymentConfirmationState
  onClose: () => void
  onConfirm: () => void
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  useEscapeKey(true, onClose)

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog payments-prototype-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="early-electricity-payment-title" aria-describedby="early-electricity-payment-description" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <p className="eyebrow">Проверка интервала оплаты</p>
            <h3 id="early-electricity-payment-title">Оплата электроэнергии раньше 30 дней</h3>
            <p>{state.row.service} · {formatPaymentMoney(parsePaymentMoney(state.row.paymentDraft))}</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть предупреждение ранней оплаты" onClick={onClose}>
            <X size={18} aria-hidden="true" />
          </button>
        </div>
        <div className="dictionary-modal-form payments-prototype-modal-form">
          <p className="confirmation-text" id="early-electricity-payment-description">
            Предыдущая оплата была {formatDateOnly(state.previousPaymentDate)} — прошло {state.daysSincePreviousPayment} календ. дн. Проверьте платеж или подтвердите продолжение.
          </p>
          <p className="form-hint">Подтверждение не меняет сумму и не требует комментария.</p>
          <div className="detail-dialog-actions">
            <button ref={cancelRef} className="ghost-button" type="button" onClick={onClose}>Вернуться к платежу</button>
            <button className="secondary-button" type="button" onClick={onConfirm}>Все равно провести</button>
          </div>
        </div>
      </section>
    </div>
  )
}

function GaragePaymentHistoryEditDialog({
  state,
  saving,
  onChange,
  onClose,
  onSubmit,
}: {
  state: GaragePaymentHistoryEditState
  saving: boolean
  onChange: (patch: Partial<Omit<GaragePaymentHistoryEditState, 'row'>>) => void
  onClose: () => void
  onSubmit: () => void
}) {
  const [pendingChanges, setPendingChanges] = useState<ChangePreview[] | null>(null)
  const dialogRef = useFocusTrap<HTMLElement>(!pendingChanges)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  useRestoreFocusOnClose(Boolean(pendingChanges))
  const confirmationDialogRef = useFocusTrap<HTMLElement>(Boolean(pendingChanges))
  const confirmationCancelRef = useFocusOnOpen<HTMLButtonElement>(Boolean(pendingChanges))
  useEscapeKey(!saving && !pendingChanges, onClose)
  useEscapeKey(Boolean(pendingChanges), () => setPendingChanges(null))

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const operation = state.row.operation
    if (!operation) {
      onChange({ error: 'Платеж нельзя изменить: операция не найдена.' })
      return
    }

    const amount = parsePaymentMoney(state.amount)
    const validationError = getIncomeValidationErrors({
      garageId: operation.garageId ?? '',
      incomeTypeId: operation.incomeTypeId ?? '',
      operationDate: state.operationDate,
      accountingMonth: `${state.accountingMonth}-01`,
      amount,
      documentNumber: state.documentNumber,
      comment: state.comment,
    })[0]
    if (validationError) {
      onChange({ error: validationError })
      return
    }

    const changes: ChangePreview[] = []
    appendChangePreview(changes, 'Сумма', formatChangeMoney(operation.amount), formatChangeMoney(amount))
    appendChangePreview(changes, 'Дата поступления', formatChangeDate(operation.operationDate), formatChangeDate(state.operationDate))
    appendChangePreview(changes, 'Месяц поступления', formatMonth(operation.accountingMonth), formatMonth(`${state.accountingMonth}-01`))
    appendChangePreview(changes, 'Документ', formatChangeText(operation.documentNumber), formatChangeText(state.documentNumber))
    appendChangePreview(changes, 'Комментарий', formatChangeText(operation.comment), formatChangeText(state.comment))
    if (changes.length === 0) {
      onClose()
      return
    }

    onChange({ error: null })
    if (changes.length === 1 && changes[0].field === 'Комментарий') {
      onSubmit()
      return
    }

    setPendingChanges(changes)
  }

  function confirmSubmit() {
    setPendingChanges(null)
    onSubmit()
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={() => {
      if (!saving && !pendingChanges) {
        onClose()
      }
    }}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog payments-prototype-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="garage-payment-edit-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <p className="eyebrow">Платеж гаража</p>
            <h3 id="garage-payment-edit-title">Изменить платеж</h3>
            <p>{state.row.purpose}</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть изменение платежа" onClick={onClose} disabled={saving}>
            <X size={18} aria-hidden="true" />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={handleSubmit}>
          <FormField label="Сумма">
            <MoneyTextInput aria-label="Сумма изменяемого платежа" min="0.01" required value={state.amount} onValueChange={(amount) => onChange({ amount })} disabled={saving} />
          </FormField>
          <FormField label="Дата">
            <LocalizedDatePicker ariaLabel="Дата изменяемого платежа" mode="date" value={state.operationDate} required onChange={(operationDate) => onChange({ operationDate })} disabled={saving} />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel="Месяц изменяемого платежа" mode="month" value={state.accountingMonth} required onChange={(accountingMonth) => onChange({ accountingMonth })} disabled={saving} />
          </FormField>
          <FormField label="Документ">
            <input aria-label="Документ изменяемого платежа" value={state.documentNumber} onChange={(event) => onChange({ documentNumber: event.target.value })} disabled={saving} />
          </FormField>
          <FormField label="Комментарий">
            <textarea aria-label="Комментарий к изменяемому платежу" rows={4} value={state.comment} onChange={(event) => onChange({ comment: event.target.value })} disabled={saving} />
          </FormField>
          {state.error ? <FormError>{state.error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button ref={cancelRef} className="ghost-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
            <button className="secondary-button" type="submit" disabled={saving}>
              <Save size={16} aria-hidden="true" />
              <span>{saving ? 'Сохраняем...' : 'Сохранить'}</span>
            </button>
          </div>
        </form>
      </section>
      {pendingChanges ? (
        <div className="modal-backdrop nested-confirmation-backdrop" role="presentation" onMouseDown={() => !saving && setPendingChanges(null)}>
          <section ref={confirmationDialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="garage-payment-edit-confirmation-title" aria-describedby="garage-payment-edit-confirmation-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Проверка изменения</p>
                <h3 id="garage-payment-edit-confirmation-title">Подтвердить изменение платежа?</h3>
                <p>{state.row.purpose}</p>
              </div>
              <button className="icon-button" type="button" aria-label="Закрыть подтверждение платежа" onClick={() => setPendingChanges(null)} disabled={saving}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p className="confirmation-text" id="garage-payment-edit-confirmation-description">Изменения — в истории.</p>
            <ChangePreviewList ariaLabel="Изменяемые поля платежа" changes={pendingChanges} />
            <div className="detail-dialog-actions contractors-dialog-actions">
              <button ref={confirmationCancelRef} className="ghost-button" type="button" onClick={() => setPendingChanges(null)} disabled={saving}>Отмена</button>
              <button className="secondary-button" type="button" onClick={confirmSubmit} disabled={saving}>
                <Save size={16} aria-hidden="true" />
                <span>{saving ? 'Сохраняем...' : 'Сохранить'}</span>
              </button>
            </div>
          </section>
        </div>
      ) : null}
    </div>
  )
}

function GaragePaymentHistoryCancelDialog({
  state,
  saving,
  required,
  onChange,
  onClose,
  onConfirm,
}: {
  state: GaragePaymentHistoryCancelState
  saving: boolean
  required: boolean
  onChange: (patch: Partial<Omit<GaragePaymentHistoryCancelState, 'row'>>) => void
  onClose: () => void
  onConfirm: () => void
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  useEscapeKey(!saving, onClose)

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={() => {
      if (!saving) {
        onClose()
      }
    }}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog payments-prototype-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="garage-payment-cancel-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <p className="eyebrow">Отмена платежа</p>
            <h3 id="garage-payment-cancel-title">Отменить платеж?</h3>
            <p>{state.row.purpose} · {formatPaymentMoney(state.row.amount)}</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть отмену платежа" onClick={onClose} disabled={saving}>
            <X size={18} aria-hidden="true" />
          </button>
        </div>
        <div className="dictionary-modal-form payments-prototype-modal-form">
          <FormField label="Причина отмены">
            <textarea aria-label="Причина отмены платежа" rows={4} required={required || state.negativeFundBalanceRequired} value={state.reason} onChange={(event) => onChange({ reason: event.target.value })} disabled={saving} />
          </FormField>
          {state.negativeFundBalanceRequired ? (
            <label className="payments-negative-fund-confirmation">
              <input type="checkbox" aria-label="Подтвердить отрицательный остаток фонда при отмене платежа" checked={state.negativeFundBalanceConfirmed} disabled={saving} onChange={(event) => onChange({ negativeFundBalanceConfirmed: event.target.checked })} />
              <span>
                <strong>После отмены платежа остаток фонда станет отрицательным.</strong>
                <small>Уже проведённые расходы останутся в учёте. Укажите причину и подтвердите исправление; оно сохранится в истории изменений.</small>
              </span>
            </label>
          ) : null}
          {state.error ? <FormError>{state.error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button ref={cancelRef} className="ghost-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
            <button className="secondary-button danger-button" type="button" onClick={onConfirm} disabled={saving}>
              <Trash2 size={16} aria-hidden="true" />
              <span>{saving ? 'Отменяем...' : 'Отменить платеж'}</span>
            </button>
          </div>
        </div>
      </section>
    </div>
  )
}

function BankDepositPrototypeDialog({
  auth,
  financeClient,
  onClose,
  onSaved,
}: {
  auth: AuthResponse
  financeClient: FinanceClient
  onClose: () => void
  onSaved: () => void
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const [operationDate, setOperationDate] = useState(getLocalDateInputValue())
  const [amount, setAmount] = useState('')
  const [comment, setComment] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = parsePaymentMoney(amount)
    if (!operationDate) {
      setError('Укажите дату сдачи кассы.')
      return
    }
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Укажите сумму сдачи больше нуля.')
      return
    }
    setSaving(true)
    setError(null)
    try {
      await financeClient.createCashBankTransfer(auth.accessToken, {
        transferDate: operationDate,
        amount: parsedAmount,
        comment: comment.trim() || undefined,
      })
      onSaved()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : 'Не удалось сохранить сдачу кассы в банк.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog bank-deposit-dialog" role="dialog" aria-modal="true" aria-labelledby="bank-deposit-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="bank-deposit-title">Учет суммы на счете в банке</h3>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть учет суммы в банке" onClick={onClose} disabled={saving}>
            <X size={18} />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form bank-deposit-form" noValidate onSubmit={handleSubmit}>
          <FormField
            className="bank-deposit-form__amount"
            label="Сумма"
            hint="Сумма будет списана из кассы и зачислена на банковский счет."
          >
            <MoneyTextInput aria-label="Сумма в банке" min="0.01" required value={amount} onValueChange={(nextAmount) => {
              setAmount(nextAmount)
              setError(null)
            }} disabled={saving} />
          </FormField>
          <FormField className="bank-deposit-form__date" label="Дата">
            <LocalizedDatePicker ariaLabel="Дата учета суммы в банке" mode="date" value={operationDate} required disabled={saving} onChange={(nextOperationDate) => {
              setOperationDate(nextOperationDate)
              setError(null)
            }} />
          </FormField>
          <FormField className="bank-deposit-form__comment" label="Комментарий">
            <textarea aria-label="Комментарий к сумме в банке" rows={4} value={comment} onChange={(event) => setComment(event.target.value)} disabled={saving} />
          </FormField>
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}><Save size={17} aria-hidden="true" /><span>{saving ? 'Сохраняем...' : 'Сохранить'}</span></button>
            <button ref={cancelRef} className="ghost-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

type SupplierExpenseServiceOption = {
  value: string
  label: string
  fundId: string
  fundName: string
  fundBalance: number | null
}

function useSupplierExpenseServices(
  supplier: SupplierDto | undefined,
  expenseTypes: AccountingTypeDto[],
  loadSupplierServices: DictionaryClient['getSupplierServices'],
  accessToken: string,
) {
  const supplierId = supplier?.id
  const [result, setResult] = useState<{
    supplierId: string
    options: SupplierExpenseServiceOption[]
    error: string | null
  } | null>(null)

  useEffect(() => {
    if (!supplierId || !loadSupplierServices) return
    const controller = new AbortController()
    void loadSupplierServices(accessToken, supplierId, controller.signal).then((items) => {
      if (controller.signal.aborted) return
      setResult({
        supplierId,
        options: items.filter((item) => item.isActive).map((item) => ({
          value: item.expenseTypeId,
          label: item.serviceName,
          fundId: item.expenseFundId,
          fundName: item.fundName,
          fundBalance: item.fundBalance,
        })),
        error: null,
      })
    }).catch((error: unknown) => {
      if (controller.signal.aborted) return
      setResult({
        supplierId,
        options: [],
        error: error instanceof Error ? error.message : 'Не удалось загрузить услуги поставщика.',
      })
    })
    return () => controller.abort()
  }, [accessToken, loadSupplierServices, supplierId])

  const primaryExpenseType = getSupplierAccrualExpenseType(supplier, expenseTypes)
  const serviceOptions = [
    ...(primaryExpenseType && supplier?.expenseFundId ? [{
      value: primaryExpenseType.id,
      label: primaryExpenseType.name,
      fundId: supplier.expenseFundId,
      fundName: supplier.expenseFundName ?? '',
      fundBalance: supplier.expenseFundBalance ?? null,
    }] : []),
    ...(result?.supplierId === supplierId ? result?.options ?? [] : []),
  ]
  return { serviceOptions, serviceLoadError: result?.supplierId === supplierId ? result?.error : null }
}

export function NewExpensePrototypeDialog({
  availableAmounts,
  expenseTypes,
  fundsClient,
  accessToken,
  preset,
  suppliers,
  loadSupplierServices,
  onClose,
  onSubmit,
}: {
  availableAmounts: [number, number]
  expenseTypes: AccountingTypeDto[]
  fundsClient: Pick<FundsClient, 'getFundOptions'>
  accessToken: string
  preset: ExpensePrototypeDialogPreset
  suppliers: SupplierDto[]
  loadSupplierServices?: DictionaryClient['getSupplierServices']
  onClose: () => void
  onSubmit: (request: ExpensePrototypeSubmitRequest) => Promise<string | null>
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const presetExpenseType = preset.expenseTypeName
    ? expenseTypes.find((expenseType) => expenseType.name.trim().toLocaleLowerCase('ru-RU') === preset.expenseTypeName?.trim().toLocaleLowerCase('ru-RU'))
    : null
  const editedRecord = preset.record
  const availableSuppliers = suppliers.filter((supplier) => Boolean(
    getSupplierAccrualExpenseType(supplier, expenseTypes) && supplier.expenseFundId,
  ))
  const initialSupplier = availableSuppliers.find((supplier) => supplier.id === (editedRecord?.supplierId ?? preset.supplierId))
    ?? availableSuppliers.find((supplier) => supplier.expenseTypeId === presetExpenseType?.id)
    ?? getFirstLinkedSupplier(availableSuppliers, expenseTypes)
  const initialPaymentSource = editedRecord?.expensePaymentSource ?? preset.expensePaymentSource
  const [expensePaymentSource, setExpensePaymentSource] = useState<ExpensePaymentSource>(initialPaymentSource)
  const isCashExpense = expensePaymentSource === 'cash'
  const funds = useExpenseFundOptions(fundsClient, accessToken, isCashExpense)
  const [supplierId, setSupplierId] = useState(editedRecord?.supplierId ?? initialSupplier?.id ?? '')
  const [expenseTypeId, setExpenseTypeId] = useState(
    (editedRecord?.expensePaymentSource ?? preset.expensePaymentSource) === 'cash'
      ? editedRecord?.expenseTypeId ?? (presetExpenseType ?? expenseTypes.find((expenseType) => !expenseType.isArchived))?.id ?? ''
      : editedRecord?.expenseTypeId ?? presetExpenseType?.id ?? getSupplierAccrualExpenseType(initialSupplier, expenseTypes)?.id ?? '',
  )
  const [expenseFundId, setExpenseFundId] = useState(editedRecord?.expenseFundId ?? (initialPaymentSource === 'cash' ? '' : initialSupplier?.expenseFundId ?? ''))
  const [expensePaymentType, setExpensePaymentType] = useState<ExpensePaymentType>(editedRecord?.expensePaymentType ?? 'with_receipt')
  const [counterpartyName, setCounterpartyName] = useState(editedRecord?.counterpartyName ?? '')
  const [confirmNegativeFundBalance, setConfirmNegativeFundBalance] = useState(false)
  const [serverFundConfirmationRequired, setServerFundConfirmationRequired] = useState(false)
  const [operationDate, setOperationDate] = useState(editedRecord?.operationDate ?? getLocalDateInputValue())
  const [accountingMonth, setAccountingMonth] = useState((editedRecord?.accountingMonth ?? preset.accountingMonth ?? getLocalDateInputValue()).slice(0, 7))
  const [amount, setAmount] = useState(editedRecord ? String(editedRecord.amount) : preset.amount ? String(preset.amount) : '')
  const [documentNumber, setDocumentNumber] = useState(editedRecord?.documentNumber ?? '')
  const [comment, setComment] = useState(editedRecord?.comment ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const selectedSupplier = suppliers.find((supplier) => supplier.id === supplierId)
  const { serviceOptions, serviceLoadError } = useSupplierExpenseServices(
    isCashExpense ? undefined : selectedSupplier, expenseTypes, loadSupplierServices, accessToken,
  )
  const selectedService = serviceOptions.find((service) => service.value === expenseTypeId)
  const knownFundBalance = isCashExpense ? null : selectedService?.fundBalance ?? null
  const needsFundConfirmation = serverFundConfirmationRequired || (knownFundBalance !== null && (parsePaymentMoney(amount) ?? 0) > knownFundBalance)
  function resetFundConfirmation() {
    setConfirmNegativeFundBalance(false)
    setServerFundConfirmationRequired(false)
  }
  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = parsePaymentMoney(amount)
    if (!isCashExpense && !supplierId) {
      setError('Для выплаты с банковского счёта выберите поставщика.')
      return
    }
    if (!expenseTypeId) {
      setError('Выберите услугу или статью выплаты.')
      return
    }
    if (!isCashExpense && !selectedService?.fundId) {
      setError('Для услуги поставщика должен быть настроен фонд расходования.')
      return
    }
    if (!operationDate) {
      setError('Укажите дату выплаты.')
      return
    }
    if (!/^\d{4}-\d{2}$/.test(accountingMonth)) {
      setError('Укажите месяц выплаты.')
      return
    }
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Укажите сумму выплаты больше нуля.')
      return
    }
    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({
        supplierId: isCashExpense ? undefined : supplierId,
        counterpartyName,
        expenseTypeId,
        expensePaymentType,
        expensePaymentSource,
        expenseFundId: (isCashExpense ? expenseFundId : selectedService?.fundId) || undefined,
        confirmNegativeFundBalance: needsFundConfirmation && confirmNegativeFundBalance,
        operationDate,
        accountingMonth: `${accountingMonth}-01`,
        amount: parsedAmount,
        documentNumber,
        comment,
        rowIndex: preset.rowIndex,
      })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      if (submitError instanceof FinanceApiError && submitError.code === 'fund_balance_insufficient') setServerFundConfirmationRequired(true)
      setError(submitError instanceof Error ? submitError.message : 'Не удалось провести выплату. Повторите попытку позже.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="new-expense-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="new-expense-title">{editedRecord ? 'Редактировать выплату' : 'Добавить выплату'}</h3>
          </div>
          <button className="icon-button" type="button" aria-label={editedRecord ? 'Закрыть редактирование выплаты' : 'Закрыть новую выплату'} onClick={onClose} disabled={saving}>
            <X size={18} />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form expense-form" noValidate onSubmit={handleSubmit}>
          <FormField className="full-payment-field" label="Источник и вид выплаты">
            <SelectControl
              aria-label="Источник выплаты"
              required
              value={expensePaymentSource}
              options={[
                { value: 'bank', label: 'Банк · поставщику' },
                { value: 'cash', label: 'Касса · эпизодическая' },
              ]}
              disabled={saving}
              onChange={(nextSource) => {
                const source = nextSource as ExpensePaymentSource
                setExpensePaymentSource(source)
                resetFundConfirmation()
                if (source === 'bank') {
                  const nextSupplier = suppliers.find((supplier) => supplier.id === supplierId) ?? initialSupplier
                  setSupplierId(nextSupplier?.id ?? '')
                  setExpenseTypeId(getSupplierAccrualExpenseType(nextSupplier, expenseTypes)?.id ?? '')
                  setExpenseFundId(nextSupplier?.expenseFundId ?? '')
                } else {
                  setExpenseTypeId(expenseTypes.find((expenseType) => !expenseType.isArchived)?.id ?? '')
                  setExpenseFundId('')
                }
                setError(null)
              }} />
          </FormField>
          <p className="form-hint full-payment-field" role="status">
            Доступно в {isCashExpense ? 'кассе' : 'банке'}: {formatMoney(availableAmounts[Number(isCashExpense)])}.
          </p>
          {!isCashExpense ? <FormField label="Поставщик">
            <SelectControl
              aria-label="Поставщик выплаты"
              required
              value={supplierId}
              options={availableSuppliers.length > 0
                ? availableSuppliers.map((supplier) => ({ value: supplier.id, label: supplier.name }))
                : [{ value: '', label: 'Нет поставщиков' }]}
              disabled={saving}
              onChange={(nextSupplierId) => {
                setSupplierId(nextSupplierId)
                const nextSupplier = suppliers.find((supplier) => supplier.id === nextSupplierId)
                setExpenseTypeId(getSupplierAccrualExpenseType(nextSupplier, expenseTypes)?.id ?? '')
                setExpenseFundId(nextSupplier?.expenseFundId ?? '')
                resetFundConfirmation()
                setError(null)
              }} />
          </FormField> : (
            <FormField label="Получатель (необязательно)" help="Можно указать имя или организацию без создания карточки поставщика.">
              <input aria-label="Получатель эпизодической выплаты" maxLength={200} value={counterpartyName} onChange={(event) => setCounterpartyName(event.target.value)} disabled={saving} />
            </FormField>
          )}
          <FormField label={isCashExpense ? 'Услуга или статья' : 'Услуга'}>
            <SelectControl
              aria-label="Услуга выплаты поставщику"
              required
              value={expenseTypeId}
              options={isCashExpense
                ? expenseTypes.filter((expenseType) => !expenseType.isArchived).map((expenseType) => ({ value: expenseType.id, label: expenseType.name }))
                : serviceOptions.length > 0 ? serviceOptions : [{ value: '', label: 'Услуга не настроена' }]}
              onChange={(nextExpenseTypeId) => {
                setExpenseTypeId(nextExpenseTypeId)
                resetFundConfirmation()
                setError(null)
              }}
              disabled={saving || (!isCashExpense && serviceOptions.length <= 1)} />
          </FormField>
          {!isCashExpense ? <p className="form-hint">
            Фонд расходования: {selectedService?.fundName || 'не настроен'}
            {selectedService?.fundId
              ? ` · доступно в фонде ${formatMoney(selectedService.fundBalance ?? 0)}`
              : ''}
          </p> : null}
          {serviceLoadError ? <FormError>{serviceLoadError}</FormError> : null}
          {isCashExpense ? <>
            {funds.loading ? <LoadingSkeleton label="Загружаем фонды расходования" rows={1} columns={1} /> : null}
            {funds.error ? <AsyncErrorState message={funds.error} onRetry={funds.reload} retrying={funds.loading} /> : null}
            <FormField label="Фонд расходования" help="Если фонд не выбран, выплата учитывается в общем нераспределённом пуле.">
              <SelectControl
                aria-label="Фонд расходования"
                value={expenseFundId}
                options={[
                  { value: '', label: 'Общий нераспределённый пул' },
                  ...funds.options.map((fund) => ({ value: fund.id, label: fund.name })),
                ]}
                disabled={saving || funds.loading}
                onChange={(nextFundId) => {
                  setExpenseFundId(nextFundId)
                  resetFundConfirmation()
                  setError(null)
                }}
              />
            </FormField>
          </> : null}
          {isCashExpense ? (
            <FormField className="full-payment-field" label="Тип выплаты">
              <SelectControl
                aria-label="Тип выплаты"
                required
                value={expensePaymentType}
                options={expensePaymentTypeOptions}
                disabled={saving}
                onChange={(nextExpensePaymentType) => {
                  setExpensePaymentType(nextExpensePaymentType as ExpensePaymentType)
                  setError(null)
                }} />
            </FormField>
          ) : null}
          <FormField label="Дата">
            <LocalizedDatePicker ariaLabel="Дата выплаты" mode="date" value={operationDate} required disabled={saving} onChange={(nextOperationDate) => {
              setOperationDate(nextOperationDate)
              setError(null)
            }} />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel="Месяц выплаты" mode="month" value={accountingMonth} required disabled={saving} onChange={(nextAccountingMonth) => {
              setAccountingMonth(nextAccountingMonth)
              setError(null)
            }} />
          </FormField>
          <FormField label="Сумма">
            <MoneyTextInput aria-label="Сумма выплаты" min="0.01" required value={amount} disabled={saving} onValueChange={(nextAmount) => {
              setAmount(nextAmount)
              resetFundConfirmation()
              setError(null)
            }} />
          </FormField>
          <NegativeFundBalanceConfirmation
            visible={Boolean(expenseFundId) && needsFundConfirmation}
            checked={confirmNegativeFundBalance}
            disabled={saving}
            onChange={(checked) => { setConfirmNegativeFundBalance(checked); setError(null) }} />
          <FormField label="Документ">
            <input aria-label="Документ выплаты" value={documentNumber} disabled={saving} onChange={(event) => setDocumentNumber(event.target.value)} />
          </FormField>
          <FormField className="full-payment-field" label="Комментарий">
            <textarea aria-label="Комментарий к выплате" rows={4} value={comment} disabled={saving} onChange={(event) => setComment(event.target.value)} />
          </FormField>
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем...' : editedRecord ? 'Сохранить изменения' : 'Провести'}</button>
            <button ref={cancelRef} className="secondary-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

function StaffPaymentPrototypeDialog({
  availableCashAmount,
  availableBankAmount,
  preset,
  staffMembers,
  onClose,
  onSubmit,
}: {
  availableCashAmount: number
  availableBankAmount: number
  preset: StaffPaymentPrototypeDialogPreset
  staffMembers: StaffMemberDto[]
  onClose: () => void
  onSubmit: (request: StaffPaymentPrototypeSubmitRequest) => Promise<string | null>
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const editedRecord = preset.record
  const [expensePaymentSource, setExpensePaymentSource] = useState<ExpensePaymentSource>(editedRecord?.expensePaymentSource ?? 'cash')
  const balance = expensePaymentSource === 'cash' ? availableCashAmount : availableBankAmount
  const availableBalance = balance + (editedRecord?.expensePaymentSource === expensePaymentSource ? editedRecord.amount : 0)
  const balanceLocation = expensePaymentSource === 'cash' ? 'В кассе' : 'На банковском счёте'
  const normalizedPresetName = preset.staffMemberName?.trim().toLocaleLowerCase('ru-RU') ?? ''
  const presetStaffMember = normalizedPresetName
    ? staffMembers.find((member) => member.fullName.trim().toLocaleLowerCase('ru-RU').includes(normalizedPresetName))
    : null
  const [staffMemberId, setStaffMemberId] = useState(editedRecord?.staffMemberId ?? preset.staffMemberId ?? presetStaffMember?.id ?? staffMembers[0]?.id ?? '')
  const [operationDate, setOperationDate] = useState(editedRecord?.operationDate ?? getLocalDateInputValue())
  const [accountingMonth, setAccountingMonth] = useState((editedRecord?.accountingMonth ?? preset.accountingMonth ?? getLocalDateInputValue()).slice(0, 7))
  const [amount, setAmount] = useState(editedRecord ? String(editedRecord.amount) : preset.amount ? String(preset.amount) : '')
  const [documentNumber, setDocumentNumber] = useState(editedRecord?.documentNumber ?? '')
  const [comment, setComment] = useState(editedRecord?.comment ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = parsePaymentMoney(amount)
    if (!staffMemberId) {
      setError('Выберите сотрудника из справочника персонала.')
      return
    }
    if (!operationDate) {
      setError('Укажите дату выплаты сотруднику.')
      return
    }
    if (!/^\d{4}-\d{2}$/.test(accountingMonth)) {
      setError('Укажите месяц выплаты сотруднику.')
      return
    }
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Укажите сумму выплаты сотруднику больше нуля.')
      return
    }
    if (parsedAmount > availableBalance) {
      setError(`${balanceLocation} недостаточно средств. Доступно ${formatMoney(availableBalance)}.`)
      return
    }

    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({
        staffMemberId,
        expensePaymentSource,
        operationDate,
        accountingMonth: `${accountingMonth}-01`,
        amount: parsedAmount,
        documentNumber,
        comment,
        rowIndex: preset.rowIndex,
      })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : 'Не удалось провести выплату сотруднику. Повторите попытку позже.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog" role="dialog" aria-modal="true" aria-labelledby="staff-payment-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="staff-payment-title">{editedRecord ? 'Редактировать выплату сотруднику' : 'Выплата сотруднику'}</h3>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть выплату сотруднику" onClick={onClose} disabled={saving}>
            <X size={18} />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={handleSubmit}>
          <FormField label="Источник выплаты">
            <SelectControl
              aria-label="Источник выплаты сотруднику"
              value={expensePaymentSource}
              options={[{ value: 'cash', label: 'Касса' }, { value: 'bank', label: 'Банковский счёт' }]}
              disabled={saving}
              onChange={(value) => {
                setExpensePaymentSource(value === 'bank' ? 'bank' : 'cash')
                setError(null)
              }}
            />
          </FormField>
          <p className="form-hint">{balanceLocation} доступно {formatMoney(availableBalance)}. Фонд расходования не требуется.</p>
          {error ? <FormError>{error}</FormError> : null}
          <FormField label="Сотрудник">
            <SelectControl
              aria-label="Сотрудник выплаты"
              required
              value={staffMemberId}
              options={staffMembers.length > 0
                ? staffMembers.map((member) => ({ value: member.id, label: `${member.fullName} · ${member.departmentName}` }))
                : [{ value: '', label: 'Нет сотрудников' }]}
              disabled={saving}
              onChange={(nextStaffMemberId) => {
                setStaffMemberId(nextStaffMemberId)
                setError(null)
              }} />
          </FormField>
          <FormField label="Дата">
            <LocalizedDatePicker ariaLabel="Дата выплаты сотруднику" mode="date" value={operationDate} required disabled={saving} onChange={(nextOperationDate) => {
              setOperationDate(nextOperationDate)
              setError(null)
            }} />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel="Месяц выплаты сотруднику" mode="month" value={accountingMonth} required disabled={saving} onChange={(nextAccountingMonth) => {
              setAccountingMonth(nextAccountingMonth)
              setError(null)
            }} />
          </FormField>
          <FormField label="Сумма">
            <MoneyTextInput aria-label="Сумма выплаты сотруднику" min="0.01" required value={amount} disabled={saving} onValueChange={(nextAmount) => {
              setAmount(nextAmount)
              setError(null)
            }} />
          </FormField>
          <FormField label="Документ">
            <input aria-label="Документ выплаты сотруднику" value={documentNumber} disabled={saving} onChange={(event) => setDocumentNumber(event.target.value)} />
          </FormField>
          <FormField label="Комментарий">
            <textarea aria-label="Комментарий к выплате сотруднику" rows={4} value={comment} disabled={saving} onChange={(event) => setComment(event.target.value)} />
          </FormField>
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем...' : editedRecord ? 'Сохранить изменения' : 'Провести'}</button>
            <button ref={cancelRef} className="secondary-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

function PayoutOperationCancelDialog({
  state,
  saving,
  required,
  onChange,
  onClose,
  onConfirm,
}: {
  state: PayoutCancelState
  saving: boolean
  required: boolean
  onChange: (reason: string) => void
  onClose: () => void
  onConfirm: () => void
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  useEscapeKey(!saving, onClose)
  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog" role="dialog" aria-modal="true" aria-labelledby="payout-cancel-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="payout-cancel-title">Удалить выплату</h3>
            <p>{state.label}</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть удаление выплаты" onClick={onClose} disabled={saving}><X size={18} aria-hidden="true" /></button>
        </div>
        <p className="form-hint">Выплата будет сторнирована, а не удалена физически. Остатки пересчитаются, запись сохранится в истории.</p>
        <FormField label="Причина удаления">
          <textarea aria-label="Причина удаления выплаты" rows={4} value={state.reason} required={required} disabled={saving} onChange={(event) => onChange(event.target.value)} />
        </FormField>
        {state.error ? <FormError>{state.error}</FormError> : null}
        <div className="detail-dialog-actions">
          <button className="secondary-button danger" type="button" disabled={saving} onClick={onConfirm}>{saving ? 'Удаляем…' : 'Удалить выплату'}</button>
          <button ref={cancelRef} className="secondary-button" type="button" disabled={saving} onClick={onClose}>Назад</button>
        </div>
      </section>
    </div>
  )
}

function StaffSalaryAdjustmentCancelDialog({
  state,
  saving,
  required,
  onChange,
  onClose,
  onConfirm,
}: {
  state: StaffSalaryAdjustmentCancelState
  saving: boolean
  required: boolean
  onChange: (reason: string) => void
  onClose: () => void
  onConfirm: () => void
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  useEscapeKey(!saving, onClose)
  const label = state.adjustment.adjustmentType === 'bonus' ? 'премию' : 'штраф'

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog" role="dialog" aria-modal="true" aria-labelledby="staff-adjustment-cancel-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="staff-adjustment-cancel-title">Отменить {label}</h3>
            <p>{state.adjustment.staffMemberName} · {formatMonth(state.adjustment.accountingMonth)} · {formatPaymentMoney(state.adjustment.amount)}</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть отмену корректировки зарплаты" onClick={onClose} disabled={saving}><X size={18} aria-hidden="true" /></button>
        </div>
        <FormField label="Причина отмены">
          <textarea aria-label="Причина отмены премии или штрафа" rows={4} value={state.reason} required={required} disabled={saving} onChange={(event) => onChange(event.target.value)} />
        </FormField>
        {state.error ? <FormError>{state.error}</FormError> : null}
        <div className="detail-dialog-actions">
          <button className="secondary-button danger" type="button" disabled={saving} onClick={onConfirm}>{saving ? 'Отменяем…' : 'Отменить запись'}</button>
          <button ref={cancelRef} className="secondary-button" type="button" disabled={saving} onClick={onClose}>Назад</button>
        </div>
      </section>
    </div>
  )
}

function StaffSalaryAccrualEditDialog({ name, month, amount, onSave, onClose }: {
  name: string
  month: string
  amount: number
  onSave: (amount: number, reason: string) => Promise<void>
  onClose: () => void
}) {
  const [actionCommentsRequired] = useActionCommentSettings()
  const [draft, setDraft] = useState(String(amount))
  const [reason, setReason] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  useEscapeKey(!saving, onClose)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const nextAmount = parsePaymentMoney(draft)
    if (!draft.trim() || !Number.isFinite(nextAmount) || nextAmount < 0) {
      setError('Укажите сумму оклада не меньше нуля.')
      return
    }
    if (actionCommentsRequired && !reason.trim()) {
      setError('Укажите основание для изменения оклада.')
      return
    }

    setSaving(true)
    setError(null)
    try {
      await onSave(nextAmount, reason.trim())
      onClose()
    } catch (error) {
      setError(error instanceof Error ? error.message : 'Не удалось сохранить оклад.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation">
      <section ref={dialogRef} className="detail-dialog" role="dialog" aria-modal="true" aria-labelledby="staff-salary-accrual-title" aria-describedby="staff-salary-accrual-description">
        <div className="detail-dialog-header">
          <div><h3 id="staff-salary-accrual-title">Изменить начисленный оклад</h3><p id="staff-salary-accrual-description">{name} · {formatMonth(month)}</p></div>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={submit}>
          {error ? <FormError>{error}</FormError> : null}
          <FormField label="Сумма оклада">
            <MoneyTextInput aria-label="Сумма оклада" value={draft} min={0} required disabled={saving} onValueChange={setDraft} />
          </FormField>
          <FormField label="Основание">
            <textarea aria-label="Основание изменения оклада" value={reason} maxLength={1000} required={actionCommentsRequired} disabled={saving} onChange={(event) => setReason(event.target.value)} />
          </FormField>
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем…' : 'Сохранить изменения'}</button>
            <button ref={cancelRef} className="ghost-button" type="button" disabled={saving} onClick={onClose}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

function StaffSalaryAdjustmentPrototypeDialog({
  preset,
  staffMembers,
  onClose,
  onSubmit,
}: {
  preset: StaffSalaryAdjustmentPrototypeDialogPreset
  staffMembers: StaffMemberDto[]
  onClose: () => void
  onSubmit: (request: StaffSalaryAdjustmentPrototypeSubmitRequest) => Promise<string | null>
}) {
  const [actionCommentsRequired] = useActionCommentSettings()
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const [staffMemberId, setStaffMemberId] = useState(preset.record?.staffMemberId ?? staffMembers[0]?.id ?? '')
  const [accountingMonth, setAccountingMonth] = useState(preset.accountingMonth)
  const [amount, setAmount] = useState(preset.record ? String(preset.record.amount) : '')
  const [documentNumber, setDocumentNumber] = useState(preset.record?.documentNumber ?? '')
  const [reason, setReason] = useState(preset.record?.reason ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const isBonus = preset.adjustmentType === 'bonus'
  const actionName = isBonus ? 'премию' : 'штраф'
  const selectedStaffMember = staffMembers.find((member) => member.id === staffMemberId)
  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = parsePaymentMoney(amount)
    if (!staffMemberId) {
      setError('Выберите сотрудника из справочника персонала.')
      return
    }
    if (!/^\d{4}-\d{2}$/.test(accountingMonth)) {
      setError(`Укажите месяц, за который начисляется ${actionName}.`)
      return
    }
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError(`Укажите сумму ${isBonus ? 'премии' : 'штрафа'} больше нуля.`)
      return
    }
    if (actionCommentsRequired && !reason.trim()) {
      setError(`Укажите основание для ${isBonus ? 'премии' : 'штрафа'}.`)
      return
    }

    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({
        staffMemberId,
        accountingMonth: `${accountingMonth}-01`,
        adjustmentType: preset.adjustmentType,
        amount: parsedAmount,
        documentNumber,
        reason,
      })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : `Не удалось начислить ${actionName}. Повторите попытку позже.`)
    } finally {
      setSaving(false)
    }
  }

  const title = preset.record
    ? isBonus ? 'Изменить премию сотруднику' : 'Изменить штраф сотруднику'
    : isBonus ? 'Начислить премию сотруднику' : 'Начислить штраф сотруднику'
  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog" role="dialog" aria-modal="true" aria-labelledby="staff-salary-adjustment-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="staff-salary-adjustment-title">{title}</h3>
          </div>
          <button className="icon-button" type="button" aria-label={`Закрыть: ${title.toLocaleLowerCase('ru-RU')}`} onClick={onClose} disabled={saving}>
            <X size={18} />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={handleSubmit}>
          <FormField
            label="Сотрудник"
            hint={selectedStaffMember ? `Месячный оклад: ${formatPaymentMoney(selectedStaffMember.rate)}` : undefined}>
            <SelectControl
              aria-label={`Сотрудник для ${isBonus ? 'премии' : 'штрафа'}`}
              required
              value={staffMemberId}
              options={staffMembers.length > 0
                ? staffMembers.map((member) => ({ value: member.id, label: `${member.fullName} · ${member.departmentName}` }))
                : [{ value: '', label: 'Нет сотрудников' }]}
              disabled={saving}
              onChange={(nextStaffMemberId) => {
                setStaffMemberId(nextStaffMemberId)
                setError(null)
              }} />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel={`Месяц ${isBonus ? 'премии' : 'штрафа'}`} mode="month" value={accountingMonth} required disabled={saving} onChange={(nextAccountingMonth) => {
              setAccountingMonth(nextAccountingMonth)
              setError(null)
            }} />
          </FormField>
          <FormField label="Сумма">
            <MoneyTextInput aria-label={`Сумма ${isBonus ? 'премии' : 'штрафа'}`} min="0.01" required value={amount} disabled={saving} onValueChange={(nextAmount) => {
              setAmount(nextAmount)
              setError(null)
            }} />
          </FormField>
          <FormField label="Документ">
            <input aria-label={`Документ ${isBonus ? 'премии' : 'штрафа'}`} value={documentNumber} disabled={saving} onChange={(event) => setDocumentNumber(event.target.value)} />
          </FormField>
          <FormField label="Основание">
            <textarea aria-label={`Основание ${isBonus ? 'премии' : 'штрафа'}`} rows={4} required={actionCommentsRequired} value={reason} disabled={saving} onChange={(event) => {
              setReason(event.target.value)
              setError(null)
            }} />
          </FormField>
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем...' : title}</button>
            <button ref={cancelRef} className="secondary-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

function NewAccrualPrototypeDialog({
  accessToken,
  loadSupplierServices,
  expenseTypes,
  preset,
  suppliers,
  onClose,
  onSubmit,
}: {
  accessToken: string
  loadSupplierServices: DictionaryClient['getSupplierServices']
  expenseTypes: AccountingTypeDto[]
  preset: SupplierAccrualPrototypeDialogPreset
  suppliers: SupplierDto[]
  onClose: () => void
  onSubmit: (request: SupplierAccrualPrototypeSubmitRequest) => Promise<string | null>
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const editedItem = preset.item
  const initialSupplier = suppliers.find((supplier) => supplier.id === preset.row?.supplierId)
    ?? getFirstLinkedSupplier(suppliers, expenseTypes)
    ?? suppliers[0]
  const [supplierId, setSupplierId] = useState(preset.row?.supplierId ?? initialSupplier?.id ?? '')
  const [expenseTypeId, setExpenseTypeId] = useState(preset.row?.expenseTypeId ?? getSupplierAccrualExpenseType(initialSupplier, expenseTypes)?.id ?? '')
  const [accountingMonth, setAccountingMonth] = useState((editedItem?.accountingMonth ?? getLocalDateInputValue()).slice(0, 7))
  const [amount, setAmount] = useState(editedItem ? String(editedItem.amount) : '')
  const [documentNumber, setDocumentNumber] = useState(editedItem?.documentNumber ?? '')
  const [comment, setComment] = useState(editedItem?.comment ?? '')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const selectedSupplier = suppliers.find((supplier) => supplier.id === supplierId)
  const { serviceOptions, serviceLoadError } = useSupplierExpenseServices(
    selectedSupplier, expenseTypes, loadSupplierServices, accessToken,
  )
  const isOriginalService = Boolean(editedItem && supplierId === preset.row?.supplierId && expenseTypeId === preset.row?.expenseTypeId)
  const selectedService = serviceOptions.find((service) => service.value === expenseTypeId)
  const accrualServiceOptions = isOriginalService && !selectedService
    ? [{ value: expenseTypeId, label: preset.row?.item ?? 'Связанная услуга' }, ...serviceOptions]
    : serviceOptions
  const fundName = isOriginalService ? preset.row?.expenseFundName : selectedService?.fundName

  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = parsePaymentMoney(amount)
    if (!supplierId) {
      setError('Выберите поставщика из справочника.')
      return
    }
    if (!expenseTypeId) {
      setError('Для выбранного поставщика не настроена услуга начисления.')
      return
    }
    if (!selectedService && !isOriginalService) {
      setError('Для услуги поставщика должен быть настроен фонд расходования.')
      return
    }
    if (!/^\d{4}-\d{2}$/.test(accountingMonth)) {
      setError('Укажите месяц начисления.')
      return
    }
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Укажите сумму начисления больше нуля.')
      return
    }

    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({
        supplierId,
        expenseTypeId,
        accountingMonth: `${accountingMonth}-01`,
        amount: parsedAmount,
        source: editedItem?.source === 'regular' ? 'regular' : 'manual',
        documentNumber,
        comment,
      })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : 'Не удалось сохранить начисление. Повторите попытку позже.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog payments-prototype-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="new-accrual-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="new-accrual-title">Начисление поставщику</h3>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть начисление поставщику" onClick={onClose} disabled={saving}>
            <X size={18} />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={handleSubmit}>
          <FormField label="Поставщик">
            <SelectControl
              aria-label="Поставщик начисления"
              required
              value={supplierId}
              options={suppliers.length > 0
                ? suppliers.map((supplier) => ({ value: supplier.id, label: supplier.name }))
                : [{ value: '', label: 'Нет поставщиков' }]}
              disabled={saving}
              onChange={(nextSupplierId) => {
                setSupplierId(nextSupplierId)
                setExpenseTypeId(getSupplierAccrualExpenseType(
                  suppliers.find((supplier) => supplier.id === nextSupplierId),
                  expenseTypes,
                )?.id ?? '')
                setError(null)
              }} />
          </FormField>
          <FormField
            label="Услуга"
            hint={`Фонд расходования: ${fundName || (isOriginalService ? 'из сохранённого начисления' : 'не настроен')}`}>
            <SelectControl
              aria-label="Услуга начисления поставщику"
              required
              value={expenseTypeId}
              options={accrualServiceOptions.length > 0 ? accrualServiceOptions : [{ value: '', label: 'Для поставщика услуга не настроена' }]}
              onChange={(value) => { setExpenseTypeId(value); setError(null) }}
              disabled={saving || accrualServiceOptions.length < 2} />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel="Месяц начисления поставщику" mode="month" value={accountingMonth} required disabled={saving} onChange={(nextAccountingMonth) => {
              setAccountingMonth(nextAccountingMonth)
              setError(null)
            }} />
          </FormField>
          <FormField label="Сумма">
            <MoneyTextInput aria-label="Сумма начисления поставщику" min="0.01" required value={amount} disabled={saving} onValueChange={(nextAmount) => {
              setAmount(nextAmount)
              setError(null)
            }} />
          </FormField>
          <FormField label="Документ">
            <input aria-label="Документ начисления поставщику" value={documentNumber} disabled={saving} onChange={(event) => setDocumentNumber(event.target.value)} />
          </FormField>
          <FormField label="Комментарий">
            <textarea aria-label="Комментарий начисления поставщику" rows={5} value={comment} disabled={saving} onChange={(event) => setComment(event.target.value)} />
          </FormField>
          {serviceLoadError ? <FormError>{serviceLoadError}</FormError> : null}
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем...' : 'Сохранить'}</button>
            <button ref={cancelRef} className="secondary-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

export function PenaltyAccrualPrototypeDialog({
  onClose,
  onSubmit,
}: {
  onClose: () => void
  onSubmit: (request: PenaltyAccrualPrototypeSubmitRequest) => Promise<string | null>
}) {
  const [actionCommentsRequired] = useActionCommentSettings()
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const [amount, setAmount] = useState('')
  const [accountingMonth, setAccountingMonth] = useState(getLocalDateInputValue().slice(0, 7))
  const [reason, setReason] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parsedAmount = parsePaymentMoney(amount)
    if (!Number.isFinite(parsedAmount) || Math.round(parsedAmount * 100) === 0) {
      setError('Укажите ненулевую сумму штрафа или скидки.')
      return
    }
    if (!/^\d{4}-\d{2}$/.test(accountingMonth)) {
      setError('Укажите месяц начисления штрафа.')
      return
    }
    if (actionCommentsRequired && !reason.trim()) {
      setError('Укажите причину начисления штрафа.')
      return
    }

    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({
        amount: parsedAmount,
        accountingMonth: `${accountingMonth}-01`,
        reason: reason.trim(),
      })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : 'Не удалось начислить штраф. Повторите попытку позже.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog" role="dialog" aria-modal="true" aria-labelledby="penalty-accrual-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="penalty-accrual-title">Начислить штраф/ Применить скидку</h3>
            <p>Положительная сумма — штраф, отрицательная — скидка. Остаток скидки зачтётся в будущих начислениях. Причина сохранится в истории изменений.</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть начисление штрафа" onClick={onClose} disabled={saving}>
            <X size={18} aria-hidden="true" />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={handleSubmit}>
          <FormField label="Сумма штрафа или скидки">
            <MoneyTextInput aria-label="Сумма штрафа или скидки" required value={amount} disabled={saving} onValueChange={(nextAmount) => {
              setAmount(nextAmount)
              setError(null)
            }} />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel="Месяц начисления штрафа" mode="month" value={accountingMonth} required disabled={saving} onChange={(nextAccountingMonth) => {
              setAccountingMonth(nextAccountingMonth)
              setError(null)
            }} />
          </FormField>
          <FormField label="Причина">
            <textarea aria-label="Причина начисления штрафа" rows={5} required={actionCommentsRequired} value={reason} disabled={saving} onChange={(event) => {
              setReason(event.target.value)
              setError(null)
            }} />
          </FormField>
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Начисляем...' : 'Начислить'}</button>
            <button ref={cancelRef} className="secondary-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

function GarageAccrualPrototypeDialog({
  irregularPayments,
  onClose,
  onSubmit,
}: {
  irregularPayments: IrregularPaymentDto[]
  onClose: () => void
  onSubmit: (request: GarageAccrualPrototypeSubmitRequest) => Promise<string | null>
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const basisOptionsId = useId()
  const [basis, setBasis] = useState('')
  const [amount, setAmount] = useState('')
  const [accountingMonth, setAccountingMonth] = useState(getLocalDateInputValue().slice(0, 7))
  const [comment, setComment] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  useEscapeKey(!saving, onClose)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!basis.trim()) {
      setError('Укажите основание начисления.')
      return
    }
    const parsedAmount = parsePaymentMoney(amount)
    if (!Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      setError('Укажите сумму начисления больше нуля.')
      return
    }
    if (!/^\d{4}-\d{2}$/.test(accountingMonth)) {
      setError('Укажите месяц начисления.')
      return
    }
    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({
        basis: basis.trim(),
        amount: parsedAmount,
        accountingMonth: `${accountingMonth}-01`,
        comment,
      })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : 'Не удалось сохранить начисление. Повторите попытку позже.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog payments-prototype-dialog--wide" role="dialog" aria-modal="true" aria-labelledby="garage-accrual-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="garage-accrual-title">Новое начисление</h3>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть начисление гаража" onClick={onClose} disabled={saving}>
            <X size={18} aria-hidden="true" />
          </button>
        </div>
        <form className="dictionary-modal-form payments-prototype-modal-form" noValidate onSubmit={handleSubmit}>
          <FormField label="Начисление">
            <input
              aria-label="Начисление гаража"
              list={basisOptionsId}
              maxLength={200}
              required
              value={basis}
              disabled={saving}
              placeholder="Выберите готовое основание или введите своё"
              onChange={(event) => {
                const nextBasis = event.target.value
                const matchedPayment = irregularPayments.find((payment) => payment.name.trim().toLocaleLowerCase('ru-RU') === nextBasis.trim().toLocaleLowerCase('ru-RU'))
                setBasis(nextBasis)
                if (matchedPayment) {
                  setAmount(String(matchedPayment.amount))
                }
                setError(null)
              }}
            />
            <datalist id={basisOptionsId}>
              {irregularPayments.map((payment) => <option key={payment.id} value={payment.name}>{formatPaymentMoney(payment.amount)}</option>)}
            </datalist>
          </FormField>
          <FormField label="Сумма">
            <MoneyTextInput
              aria-label="Сумма нерегулярного начисления гаража"
              min="0.01"
              required
              value={amount}
              disabled={saving}
              onValueChange={(nextAmount) => {
                setAmount(nextAmount)
                setError(null)
              }}
            />
          </FormField>
          <FormField label="Месяц">
            <LocalizedDatePicker ariaLabel="Месяц начисления гаража" mode="month" value={accountingMonth} required disabled={saving} onChange={(nextAccountingMonth) => {
              setAccountingMonth(nextAccountingMonth)
              setError(null)
            }} />
          </FormField>
          <FormField label="Комментарий">
            <textarea aria-label="Комментарий к начислению гаража" rows={5} value={comment} disabled={saving} onChange={(event) => setComment(event.target.value)} />
          </FormField>
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем...' : 'Ок'}</button>
            <button ref={cancelRef} className="secondary-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
      </section>
    </div>
  )
}

function FullPaymentPrototypeDialog({
  periodOptions,
  onClose,
  onSubmit,
}: {
  periodOptions: FullPaymentPrototypePeriodOption[]
  onClose: () => void
  onSubmit: (request: FullPaymentPrototypeSubmitRequest) => Promise<string | null>
}) {
  const dialogRef = useFocusTrap<HTMLElement>(true)
  const cancelRef = useFocusOnOpen<HTMLButtonElement>(true)
  const [period, setPeriod] = useState(periodOptions[0]?.value ?? 'full')
  const [amount, setAmount] = useState(() => periodOptions[0]?.debt ?? 0)
  const [comment, setComment] = useState('')
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)
  useEscapeKey(!saving, onClose)

  const selectedDebt = periodOptions.find((option) => option.value === period)?.debt ?? 0
  const selectedOption = periodOptions.find((option) => option.value === period)
  const visiblePlanLines = (selectedOption?.lines ?? []).reduce<{
    lines: FullPaymentPrototypePlanLine[]
    remainingAmount: number
  }>((plan, line) => {
    const allocatedAmount = Math.min(toMoneyMinorUnits(line.amount), plan.remainingAmount)
    return {
      lines: allocatedAmount > 0 ? [...plan.lines, { ...line, amount: allocatedAmount / 100 }] : plan.lines,
      remainingAmount: plan.remainingAmount - allocatedAmount,
    }
  }, {
    lines: [],
    remainingAmount: Number.isFinite(amount) ? Math.max(toMoneyMinorUnits(amount), 0) : 0,
  }).lines
  const hasDebt = periodOptions.some((option) => option.debt > 0)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!Number.isFinite(amount) || amount <= 0) {
      setError('Укажите сумму полной оплаты больше нуля.')
      return
    }
    if (amount > selectedDebt) {
      setError(`Сумма оплаты не может превышать долг ${formatPaymentMoney(selectedDebt)}.`)
      return
    }

    setSaving(true)
    setError(null)
    try {
      const submitError = await onSubmit({ period, amount, comment })
      if (submitError) {
        setError(submitError)
        return
      }
      onClose()
    } catch (submitError) {
      setError(submitError instanceof Error ? submitError.message : 'Не удалось провести полную оплату. Повторите попытку позже.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={saving ? undefined : onClose}>
      <section ref={dialogRef} className="detail-dialog payments-prototype-dialog full-payment-dialog" role="dialog" aria-modal="true" aria-labelledby="full-payment-title" onMouseDown={(event) => event.stopPropagation()}>
        <div className="detail-dialog-header">
          <div>
            <h3 id="full-payment-title">Полная оплата</h3>
            <p>Выберите период и сумму.</p>
          </div>
          <button className="icon-button" type="button" aria-label="Закрыть полную оплату" onClick={onClose} disabled={saving}>
            <X size={18} aria-hidden="true" />
          </button>
        </div>
        {!hasDebt ? (
          <>
            <div className="full-payment-empty" role="status" aria-live="polite">
              <span className="full-payment-empty__icon" aria-hidden="true"><WalletCards size={22} /></span>
              <div>
                <strong>Задолженности для оплаты нет</strong>
                <p>По выбранному гаражу нет долга за загруженный расчетный период.</p>
              </div>
            </div>
            <div className="detail-dialog-actions">
              <button ref={cancelRef} className="ghost-button" type="button" onClick={onClose}>Закрыть</button>
            </div>
          </>
        ) : (
        <form className="dictionary-modal-form payments-prototype-modal-form full-payment-form" noValidate onSubmit={handleSubmit}>
          <div className="full-payment-fields">
            <FormField className="full-payment-field" label="Расчетный период">
              <SelectControl
                aria-label="Период полной оплаты"
                required
                value={period}
                options={periodOptions.filter((option) => option.debt > 0).map((option) => ({ value: option.value, label: option.label }))}
                disabled={saving}
                onChange={(nextPeriod) => {
                  const nextDebt = periodOptions.find((option) => option.value === nextPeriod)?.debt ?? 0
                  setPeriod(nextPeriod)
                  setAmount(nextDebt)
                  setError(null)
                }}
              />
            </FormField>
            <FormField className="full-payment-field full-payment-amount" label="Сумма оплаты" hint={`Доступный долг: ${formatPaymentMoney(selectedDebt)} руб.`}>
              <MoneyInput aria-label="Сумма полной оплаты" min="0.01" max={selectedDebt} required value={amount} onValueChange={(nextAmount) => {
                setAmount(nextAmount)
                setError(null)
              }} disabled={saving} />
            </FormField>
          </div>
          <FormField className="full-payment-field" label="Комментарий" hint="Необязательно">
            <textarea aria-label="Комментарий к полной оплате" rows={3} value={comment} onChange={(event) => setComment(event.target.value)} disabled={saving} />
          </FormField>
          <div className="full-payment-fields full-payment-distribution" role="status" aria-live="polite">
            <strong>Распределение выбранной суммы</strong>
            {visiblePlanLines.length > 0 ? (
              <ul aria-label="Распределение полной оплаты">
                {visiblePlanLines.map((line) => (
                  <li key={line.key}>
                    {line.label} ({line.periodLabel}) — <strong>{formatPaymentMoney(line.amount)} руб.</strong>
                  </li>
                ))}
              </ul>
            ) : <p>Укажите сумму, чтобы увидеть её распределение.</p>}
          </div>
          {error ? <FormError>{error}</FormError> : null}
          <div className="detail-dialog-actions">
            <button className="secondary-button" type="submit" disabled={saving}>{saving ? 'Сохраняем...' : 'Провести оплату'}</button>
            <button ref={cancelRef} className="ghost-button" type="button" onClick={onClose} disabled={saving}>Отмена</button>
          </div>
        </form>
        )}
      </section>
    </div>
  )
}
