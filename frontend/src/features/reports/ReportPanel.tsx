import { useCallback, useEffect, useId, useRef, useState } from 'react'
import type { CSSProperties, ReactNode } from 'react'
import { FileSpreadsheet, FileText, LoaderCircle, Pencil, Search, Trash2, X } from 'lucide-react'
import type { FundsClient } from '../../services/fundsApi'
import type { AuthResponse } from '../../services/authApi'
import type { DictionaryClient, GarageDto } from '../../services/dictionariesApi'
import type { ServiceReportQuery } from '../../services/serviceReportsApi'
import type { BankDepositReportDto, CashPaymentReportDto, ConsolidatedReportDto, ExpenseReportDto, FeeReportDto, FundChangeReportDto, GarageDetailReportDto, GarageReportQuickListDto, IncomeReportDto, ReportClient } from '../../services/reportsApi'
import { AsyncErrorState, BackgroundRefreshStatus, EmptyState, LoadingSkeleton, TableLoadingState } from '../../shared/AsyncState'
import { scheduleDebouncedRequest } from '../../shared/debouncedRequest'
import { buildReportFileName, buildSnapshotReportFileName, downloadBlob } from '../../shared/fileExports'
import { ForegroundDialogError, FormError } from '../../shared/formFeedback'
import { FormField } from '../../shared/FormField'
import { useCloseOnOutsidePointer, useEscapeKey, useFocusOnOpen, useFocusTrap, useRestoreFocusOnClose } from '../../shared/focusHooks'
import { formatCount, formatDateOnly, formatMoney, formatMonth, getCurrentMonthInputValue, getLocalDateInputValue } from '../../shared/formatters'
import { LocalizedDatePicker } from '../../shared/LocalizedDatePicker'
import { ReportPeriodQuickSelect } from '../../shared/ReportPeriodQuickSelect'
import { filterAndRankReportOptions } from '../../shared/reportFilters'
import type { RankableReportFilterOption } from '../../shared/reportFilters'
import { advanceReportSort } from '../../shared/reportSorting'
import type { ReportSort } from '../../shared/reportSorting'
import { SelectControl } from '../../shared/SelectControl'
import { ToastViewport } from '../../shared/Toast'
import { useActionCommentSettings } from '../../shared/ActionCommentSettings'
import { useToast } from '../../shared/useToast'
import { getReportDateRangeValidationErrors } from '../../shared/validation'
import { loadStoredWorkspaceView, saveStoredWorkspaceView, workspaceViewStorageKeys } from '../../shared/workspaceViewState'
import { ServiceReportPanel } from './ServiceReportPanel'

type ReportWorkbookTab = 'consolidated' | 'garages' | 'payouts' | 'income' | 'dailyServices' | 'serviceDebt' | 'cashPayments' | 'bankDeposits' | 'fees' | 'funds'
type ReportMonthlyFilterKey = 'consolidated' | 'garages' | 'payouts'
type ReportDateFilterKey = 'income' | 'cashPayments' | 'bankDeposits' | 'funds'

type ReportMonthRange = {
  monthFrom: string
  monthTo: string
}

type ReportDateRange = {
  dateFrom: string
  dateTo: string
}

const reportFullViewLimit = 5000
const reportDictionarySearchLimit = 20
const reportGarageBrowseLimit = 100
const reportGarageFilterPanelDefaultSize = { width: 760, height: 480 }

function normalizeGarageFilterPanelSize(value: unknown): ReportGarageFilterPanelSize {
  const saved = value && typeof value === 'object' ? value as Partial<ReportGarageFilterPanelSize> : {}
  const dimension = (candidate: unknown, fallback: number, minimum: number) =>
    typeof candidate === 'number' && Number.isFinite(candidate)
      ? Math.max(minimum, candidate)
      : fallback

  return {
    width: dimension(saved.width, reportGarageFilterPanelDefaultSize.width, 320),
    height: dimension(saved.height, reportGarageFilterPanelDefaultSize.height, 240),
  }
}

function getReportExportSuccessMessage(extension: 'xlsx' | 'pdf') {
  return `Отчет ${extension.toUpperCase()} готов.`
}

type ReportGarageFilterPanelSize = typeof reportGarageFilterPanelDefaultSize

type ReportFilterOption = RankableReportFilterOption

type ReportColumn = {
  label: string
  sortField?: string
}

type GarageQuickListEditor = {
  id: string | null
  version?: string
  name: string
  garageIds: string[]
}

function ReportCheckboxMultiSelect({
  label,
  ariaLabel,
  allLabel,
  placeholder,
  resultsAriaLabel,
  selectedAriaLabel,
  options,
  selectedValues,
  required,
  openOnFocus = false,
  loadOptions,
  actions,
  onChange,
}: {
  label: string
  ariaLabel: string
  allLabel: string
  placeholder: string
  resultsAriaLabel: string
  selectedAriaLabel: string
  options: ReportFilterOption[]
  selectedValues: string[]
  required?: boolean
  openOnFocus?: boolean
  loadOptions?: (search: string, signal: AbortSignal) => Promise<ReportFilterOption[]>
  actions?: ReactNode
  onChange: (values: string[]) => void
}) {
  const searchId = useId()
  const listId = useId()
  const statusId = useId()
  const [search, setSearch] = useState('')
  const [searchOpen, setSearchOpen] = useState(false)
  const wrapRef = useCloseOnOutsidePointer<HTMLDivElement>(searchOpen, setSearchOpen)
  const [remoteOptions, setRemoteOptions] = useState<ReportFilterOption[]>([])
  const [remoteLoading, setRemoteLoading] = useState(false)
  const [remoteError, setRemoteError] = useState<string | null>(null)
  const normalizedSearch = search.trim().toLocaleLowerCase('ru-RU')
  const openSearch = () => setSearchOpen(openOnFocus || !!normalizedSearch)
  const availableOptions = Array.from(new Map([...options, ...remoteOptions].map((option) => [option.value, option])).values())
  const filteredOptions = normalizedSearch
    ? filterAndRankReportOptions(availableOptions, normalizedSearch).slice(0, 20)
    : openOnFocus ? filterAndRankReportOptions(availableOptions, '') : []
  const selectedOptions = selectedValues
    .map((value) => availableOptions.find((option) => option.value === value))
    .filter((option): option is ReportFilterOption => Boolean(option))
  const shouldShowResults = searchOpen && (openOnFocus || normalizedSearch.length > 0)

  useEffect(() => {
    if (!loadOptions || !searchOpen || (!openOnFocus && normalizedSearch.length === 0)) {
      return undefined
    }

    return scheduleDebouncedRequest({
      delay: 250,
      request: (signal) => loadOptions(normalizedSearch, signal),
      onStart: () => {
        setRemoteLoading(true)
        setRemoteError(null)
      },
      onSuccess: (loaded) => {
        setRemoteOptions((current) => Array.from(new Map([...current, ...loaded].map((option) => [option.value, option])).values()))
        setRemoteLoading(false)
      },
      onError: (error) => {
        setRemoteError(error instanceof Error ? error.message : 'Не удалось выполнить поиск.')
        setRemoteLoading(false)
      },
    })
  }, [loadOptions, normalizedSearch, openOnFocus, searchOpen])

  function toggleSelection(value: string) {
    onChange(selectedValues.includes(value)
      ? selectedValues.filter((selectedValue) => selectedValue !== value)
      : [...selectedValues, value])
  }

  function selectFirstResult() {
    const firstOption = filteredOptions[0]
    if (firstOption) {
      toggleSelection(firstOption.value)
    }
  }

  return (
    <div className={`report-workbook-filter-wide report-checkbox-picker${actions ? ' report-checkbox-picker--with-actions' : ''}`} data-required={required}>
      <label className="form-field-label" htmlFor={searchId}>{label}</label>
      <div
        ref={wrapRef}
        className="payments-prototype-search-wrap"
        onKeyDown={(event) => {
          if (event.key === 'Escape' && searchOpen) {
            event.preventDefault()
            event.stopPropagation()
            event.currentTarget.querySelector<HTMLInputElement>('[role="combobox"]')?.focus()
            setSearchOpen(false)
          }
        }}
      >
        <label className="payments-prototype-search">
          <Search size={18} aria-hidden="true" />
          <input
            id={searchId}
            role="combobox"
            aria-label={ariaLabel}
            aria-expanded={shouldShowResults}
            aria-controls={listId}
            aria-describedby={statusId}
            aria-required={required || undefined}
            aria-invalid={required ? selectedValues.length === 0 : undefined}
            placeholder={placeholder}
            value={search}
            onFocus={openSearch}
            onClick={openSearch}
            onChange={(event) => {
              setSearch(event.target.value)
              setSearchOpen(openOnFocus || !!event.target.value.trim())
            }}
            onKeyDown={(event) => {
              if (event.key === 'Escape') {
                event.preventDefault()
                if (searchOpen) event.stopPropagation()
                setSearchOpen(false)
              } else if (event.key === 'Enter') {
                event.preventDefault()
                selectFirstResult()
              }
            }}
          />
        </label>
        {shouldShowResults ? (
          <div className="payments-prototype-search-results" id={listId} role="listbox" aria-label={resultsAriaLabel}>
            {filteredOptions.length > 0 ? filteredOptions.map((option) => (
              <label className="payments-prototype-search-option" key={option.value} role="option" aria-selected={selectedValues.includes(option.value)}>
                <input
                  type="checkbox"
                  aria-label={`Выбрать ${option.label.toLocaleLowerCase('ru-RU')}${option.description ? `, ${option.description.toLocaleLowerCase('ru-RU')}` : ''}`}
                  checked={selectedValues.includes(option.value)}
                  onChange={() => toggleSelection(option.value)}
                />
                <span>
                  <strong>{option.label}</strong>
                  {option.description ? <small>{option.description}</small> : null}
                </span>
              </label>
            )) : remoteLoading ? null : <span className="payments-prototype-search-empty">Ничего не найдено</span>}
          </div>
        ) : null}
      </div>
      {actions}
      {selectedValues.length === 0 ? (
        <span className="report-workbook-multi-select-status" id={statusId} role="status" aria-live="polite">{allLabel}</span>
      ) : null}
      {remoteLoading ? <span className="report-filter-search-status" role="status">Ищем…</span> : null}
      {remoteError ? <ForegroundDialogError><span className="report-filter-search-error" role="alert">{remoteError}</span></ForegroundDialogError> : null}
      {selectedOptions.length > 0 ? (
        <div className="payments-prototype-selected-garages report-checkbox-picker-selected" aria-label={selectedAriaLabel}>
          <div className="payments-prototype-selected-heading">
            <span id={statusId} role="status" aria-live="polite">Выбрано: {selectedOptions.length}</span>
            <button className="ghost-button" type="button" onClick={() => onChange([])}>Очистить</button>
          </div>
          <div className="payments-prototype-selected-list">
            {selectedOptions.map((option) => (
              <div className="report-checkbox-picker-selected-item" key={option.value}>
                <span>
                  <strong>{option.label}</strong>
                  {option.description ? <small>{option.description}</small> : null}
                </span>
                <button
                  className="icon-button payments-prototype-selected-remove"
                  type="button"
                  aria-label={`Убрать ${option.label.toLocaleLowerCase('ru-RU')} из выбранных`}
                  title="Убрать из выбранных"
                  onClick={() => toggleSelection(option.value)}
                >
                  <X size={14} aria-hidden="true" />
                </button>
              </div>
            ))}
          </div>
        </div>
      ) : null}
    </div>
  )
}

const reportWorkbookTabs: Array<{ key: ReportWorkbookTab; label: string; compactLabel?: readonly [string, string] }> = [
  { key: 'consolidated', label: 'Консолидированный' },
  { key: 'garages', label: 'По гаражам' },
  { key: 'payouts', label: 'По выплатам' },
  { key: 'income', label: 'Поступления' },
  { key: 'dailyServices', label: 'Оплата по услугам', compactLabel: ['Оплата по', 'услугам'] },
  { key: 'serviceDebt', label: 'Задолженность' },
  { key: 'cashPayments', label: 'Оплаты из кассы', compactLabel: ['Оплаты из', 'кассы'] },
  { key: 'bankDeposits', label: 'Сдача кассы в банк', compactLabel: ['Сдача кассы', 'в банк'] },
  { key: 'fees', label: 'Сборы' },
  { key: 'funds', label: 'Изменение фондов', compactLabel: ['Изменение', 'фондов'] },
]

function getReportMonthStart(monthValue: string) {
  return `${monthValue}-01`
}

function getReportMonthEnd(monthValue: string) {
  const [year, month] = monthValue.split('-').map(Number)
  return getLocalDateInputValue(new Date(year, month, 0))
}

function formatReportAmount(value: number | undefined) {
  return value === undefined ? '—' : formatMoney(value)
}


function scheduleReportLoad<T>(request: (signal: AbortSignal) => Promise<T>, onSuccess: (report: T) => void, setLoading: (value: boolean) => void, setError: (value: string | null) => void) {
  return scheduleDebouncedRequest({
    delay: 0,
    request,
    onStart: () => { setLoading(true); setError(null) },
    onSuccess: (report) => { onSuccess(report); setLoading(false) },
    onError: (caught) => { setError(caught instanceof Error ? caught.message : 'Не удалось загрузить отчёт.'); setLoading(false) },
  })
}


function renderReportTotal(label: string, amount: number | undefined) {
  return <div className="report-workbook-summary-row report-workbook-summary-row--single"><span><strong>{label}</strong><b>{formatReportAmount(amount)}</b></span></div>
}
function renderReportLoadingState(primaryLoading: boolean, refreshing: boolean) {
  if (refreshing) {
    return <BackgroundRefreshStatus label="Обновляем отчёт" />
  }

  return primaryLoading ? <TableLoadingState label="Загружаем отчёт" /> : null
}

export function ReportPanel({ auth, dictionaryClient, reportClient, fundsClient }: { auth: AuthResponse; dictionaryClient: DictionaryClient; reportClient: ReportClient; fundsClient: FundsClient }) {
  const [actionCommentsRequired] = useActionCommentSettings()
  const { toast, showToast, dismissToast } = useToast()
  const today = getLocalDateInputValue()
  const currentMonth = getCurrentMonthInputValue(today)
  const [activeReportTab, setActiveReportTab] = useState<ReportWorkbookTab>(() => loadStoredWorkspaceView(
    workspaceViewStorageKeys.reportsTab,
    reportWorkbookTabs.map((tab) => tab.key),
    'consolidated',
  ))
  useEffect(() => {
    saveStoredWorkspaceView(workspaceViewStorageKeys.reportsTab, activeReportTab)
  }, [activeReportTab])
  const [reportSorts, setReportSorts] = useState<Partial<Record<ReportWorkbookTab, ReportSort>>>({})
  const [servicePaymentQuery, setServicePaymentQuery] = useState<ServiceReportQuery>()
  const [serviceDebtQuery, setServiceDebtQuery] = useState<ServiceReportQuery>()
  const [paymentSelectedGarage, setPaymentSelectedGarage] = useState<GarageDto | null>(null)
  const [debtSelectedGarage, setDebtSelectedGarage] = useState<GarageDto | null>(null)
  const [monthlyFilters, setMonthlyFilters] = useState<Record<ReportMonthlyFilterKey, ReportMonthRange>>({
    consolidated: { monthFrom: currentMonth, monthTo: currentMonth },
    garages: { monthFrom: currentMonth, monthTo: currentMonth },
    payouts: { monthFrom: currentMonth, monthTo: currentMonth },
  })
  const [dateFilters, setDateFilters] = useState<Record<ReportDateFilterKey, ReportDateRange>>({
    income: { dateFrom: today, dateTo: today },
    cashPayments: { dateFrom: today, dateTo: today },
    bankDeposits: { dateFrom: today, dateTo: today },
    funds: { dateFrom: today, dateTo: today },
  })
  const activeMonthRange = monthlyFilters[activeReportTab as ReportMonthlyFilterKey]
  const activeDateRange = dateFilters[activeReportTab as ReportDateFilterKey]
  const reportPeriodError = activeMonthRange || activeDateRange
    ? getReportDateRangeValidationErrors(
      activeMonthRange ? getReportMonthStart(activeMonthRange.monthFrom) : activeDateRange.dateFrom,
      activeMonthRange ? getReportMonthStart(activeMonthRange.monthTo) : activeDateRange.dateTo,
      'периода отчета',
    ).join(' ') : ''
  useEffect(() => {
    if (reportPeriodError) showToast(reportPeriodError, 'error')
    else dismissToast()
  }, [dismissToast, reportPeriodError, showToast])
  const [selectedFundIds, setSelectedFundIds] = useState<string[]>([])
  const [manualFundChangesOnly, setManualFundChangesOnly] = useState(false)
  const [fundFilterOptions, setFundFilterOptions] = useState<ReportFilterOption[]>([])
  const [selectedGarageIds, setSelectedGarageIds] = useState<string[]>([])
  const [garageFiltersOpen, setGarageFiltersOpen] = useState(false)
  const garageFilterPanelStorageKey = `garagebalance.reports.garageFilterPanelSize.${auth.user.id}`
  const [garageFilterPanelSize] = useState<ReportGarageFilterPanelSize>(() => {
    try {
      return normalizeGarageFilterPanelSize(JSON.parse(window.localStorage.getItem(garageFilterPanelStorageKey) ?? '{}'))
    } catch {
      return reportGarageFilterPanelDefaultSize
    }
  })
  const [garageQuickLists, setGarageQuickLists] = useState<GarageReportQuickListDto[]>([])
  const [selectedGarageQuickListId, setSelectedGarageQuickListId] = useState('')
  const [garageQuickListsLoading, setGarageQuickListsLoading] = useState(false)
  const [garageQuickListError, setGarageQuickListError] = useState<string | null>(null)
  const [garageQuickListMessage, setGarageQuickListMessage] = useState<string | null>(null)
  const [garageQuickListEditor, setGarageQuickListEditor] = useState<GarageQuickListEditor | null>(null)
  const [garageQuickListDeleteTarget, setGarageQuickListDeleteTarget] = useState<GarageReportQuickListDto | null>(null)
  const [garageQuickListDeleteReason, setGarageQuickListDeleteReason] = useState('')
  const [garageQuickListSaving, setGarageQuickListSaving] = useState(false)
  const quickListReloadRef = useRef<AbortController | null>(null)

  useEffect(() => () => quickListReloadRef.current?.abort(), [activeReportTab, auth.accessToken, reportClient])
  const [selectedCounterpartyKeys, setSelectedCounterpartyKeys] = useState<string[]>([])
  const [selectedIncomeGarageIds, setSelectedIncomeGarageIds] = useState<string[]>([])
  const [selectedFeeEntryIds, setSelectedFeeEntryIds] = useState<string[]>([])
  const [feeFilterOptions, setFeeFilterOptions] = useState<ReportFilterOption[]>([])
  const [garageFilterOptions, setGarageFilterOptions] = useState<ReportFilterOption[]>([])
  const [counterpartyFilterOptions, setCounterpartyFilterOptions] = useState<ReportFilterOption[]>([])
  const [consolidatedReport, setConsolidatedReport] = useState<ConsolidatedReportDto | null>(null)
  const [consolidatedReportLoading, setConsolidatedReportLoading] = useState(true)
  const [consolidatedReportError, setConsolidatedReportError] = useState<string | null>(null)
  const [garageReport, setGarageReport] = useState<GarageDetailReportDto | null>(null)
  const [garageReportLoading, setGarageReportLoading] = useState(false)
  const [garageReportError, setGarageReportError] = useState<string | null>(null)
  const [payoutReport, setPayoutReport] = useState<ExpenseReportDto | null>(null)
  const [payoutReportLoading, setPayoutReportLoading] = useState(false)
  const [payoutReportError, setPayoutReportError] = useState<string | null>(null)
  const [incomeReport, setIncomeReport] = useState<IncomeReportDto | null>(null)
  const [incomeReportLoading, setIncomeReportLoading] = useState(false)
  const [incomeReportError, setIncomeReportError] = useState<string | null>(null)
  const [cashPaymentReport, setCashPaymentReport] = useState<CashPaymentReportDto | null>(null)
  const [cashPaymentReportLoading, setCashPaymentReportLoading] = useState(false)
  const [cashPaymentReportError, setCashPaymentReportError] = useState<string | null>(null)
  const [bankDepositReport, setBankDepositReport] = useState<BankDepositReportDto | null>(null)
  const [bankDepositReportLoading, setBankDepositReportLoading] = useState(false)
  const [bankDepositReportError, setBankDepositReportError] = useState<string | null>(null)
  const [feeReport, setFeeReport] = useState<FeeReportDto | null>(null)
  const [feeReportLoading, setFeeReportLoading] = useState(false)
  const [feeReportError, setFeeReportError] = useState<string | null>(null)
  const [feeDebtorsVisible, setFeeDebtorsVisible] = useState(false)
  const [feeDetailMode, setFeeDetailMode] = useState<'debtors' | 'all'>('debtors')
  const [feeDetailOrigin, setFeeDetailOrigin] = useState<{ selectedIds: string[]; showGarages: boolean; mode: 'debtors' | 'all' } | null>(null)
  const [garageAccrualsGrouped, setGarageAccrualsGrouped] = useState(false)
  const [incomePaymentsGrouped, setIncomePaymentsGrouped] = useState(true)
  const [reportExporting, setReportExporting] = useState<string | null>(null)
  const [fundChangeReport, setFundChangeReport] = useState<FundChangeReportDto | null>(null)
  const [fundChangeReportLoading, setFundChangeReportLoading] = useState(false)
  const [fundChangeReportError, setFundChangeReportError] = useState<string | null>(null)
  const [reportReloadRevision, setReportReloadRevision] = useState(0)
  const [reportQueries] = useState(() => new WeakMap<object, string>())
  const garageQuickListDialogRef = useFocusTrap<HTMLElement>(garageQuickListEditor !== null)
  useRestoreFocusOnClose(garageQuickListEditor !== null)
  const garageQuickListNameRef = useFocusOnOpen<HTMLInputElement>(garageQuickListEditor !== null)
  const garageQuickListDeleteDialogRef = useFocusTrap<HTMLElement>(garageQuickListDeleteTarget !== null)
  useRestoreFocusOnClose(garageQuickListDeleteTarget !== null)
  const garageQuickListDeleteCancelRef = useFocusOnOpen<HTMLButtonElement>(garageQuickListDeleteTarget !== null)
  useEscapeKey(garageQuickListEditor !== null && !garageQuickListSaving, () => setGarageQuickListEditor(null))
  useEscapeKey(garageQuickListDeleteTarget !== null && !garageQuickListSaving, () => setGarageQuickListDeleteTarget(null))
  const garageFiltersRef = useCloseOnOutsidePointer<HTMLDetailsElement>(garageFiltersOpen && !garageQuickListEditor && !garageQuickListDeleteTarget, setGarageFiltersOpen)
  function closeGarageFilters() {
    setGarageFiltersOpen(false)
    garageFiltersRef.current?.querySelector('summary')?.focus()
  }
  useEscapeKey(garageFiltersOpen && !garageQuickListEditor && !garageQuickListDeleteTarget, closeGarageFilters)

  const reportQueryCriteria = {
    consolidated: [monthlyFilters.consolidated, reportSorts.consolidated],
    garages: [monthlyFilters.garages, selectedGarageIds, garageAccrualsGrouped, reportSorts.garages],
    payouts: [monthlyFilters.payouts, selectedCounterpartyKeys, reportSorts.payouts],
    income: [dateFilters.income, selectedIncomeGarageIds, incomePaymentsGrouped, reportSorts.income],
    dailyServices: [servicePaymentQuery],
    serviceDebt: [serviceDebtQuery],
    cashPayments: [dateFilters.cashPayments, reportSorts.cashPayments],
    bankDeposits: [dateFilters.bankDeposits, reportSorts.bankDeposits],
    fees: [selectedFeeEntryIds, reportSorts.fees],
    funds: [dateFilters.funds, selectedFundIds, manualFundChangesOnly, reportSorts.funds],
  }[activeReportTab]
  const currentReportQuery = JSON.stringify([auth.accessToken, reportQueryCriteria])

  const loadFundFilterOptions = useCallback(async (_search: string, signal: AbortSignal) => {
    const funds = await fundsClient.getFunds(auth.accessToken, signal, true)
    const options = funds.map((fund) => ({ value: fund.id, label: fund.name, description: fund.isArchived ? 'Архивный фонд' : undefined }))
    if (!signal.aborted) setFundFilterOptions(options)
    return options
  }, [auth.accessToken, fundsClient])

  const loadGarageFilterOptions = useCallback(async (search: string, signal: AbortSignal) => {
    const resultLimit = search ? reportDictionarySearchLimit : reportGarageBrowseLimit
    const garages = dictionaryClient.getGaragesPage
      ? (await dictionaryClient.getGaragesPage(auth.accessToken, search || undefined, 0, resultLimit, false, 'number', 'asc', false, {}, signal)).items
      : await dictionaryClient.getGarages(auth.accessToken, search || undefined, resultLimit, false, signal)
    const options = garages
      .filter((garage) => !garage.isArchived)
      .map((garage) => ({ value: garage.id, label: `Гараж ${garage.number}`, description: garage.ownerName ?? 'Без владельца', rankingValue: garage.number }))
    if (!signal.aborted) {
      setGarageFilterOptions((current) => Array.from(new Map([...current, ...options].map((option) => [option.value, option])).values()))
    }
    return options
  }, [auth.accessToken, dictionaryClient])

  const loadCounterpartyFilterOptions = useCallback(async (search: string, signal: AbortSignal) => {
    const [suppliers, staffMembers] = await Promise.all([
      dictionaryClient.getSuppliersPage
        ? dictionaryClient.getSuppliersPage(auth.accessToken, undefined, search || undefined, 0, reportDictionarySearchLimit, false, 'name', 'asc', signal).then((page) => page.items)
        : dictionaryClient.getSuppliers(auth.accessToken, undefined, search || undefined, reportDictionarySearchLimit, false, signal),
      dictionaryClient.getStaffMembersPage
        ? dictionaryClient.getStaffMembersPage(auth.accessToken, undefined, search || undefined, 0, reportDictionarySearchLimit, false, 'fullName', 'asc', signal).then((page) => page.items)
        : dictionaryClient.getStaffMembers(auth.accessToken, undefined, search || undefined, reportDictionarySearchLimit, false, signal),
    ])
    const options = [
      ...suppliers.filter((supplier) => !supplier.isArchived).map((supplier) => ({ value: `supplier:${supplier.id}`, label: supplier.name, description: 'Поставщик' })),
      ...staffMembers.filter((member) => !member.isArchived).map((member) => ({ value: `staff:${member.id}`, label: member.fullName, description: 'Сотрудник' })),
    ]
    if (!signal.aborted) {
      setCounterpartyFilterOptions((current) => Array.from(new Map([...current, ...options].map((option) => [option.value, option])).values()))
    }
    return options
  }, [auth.accessToken, dictionaryClient])

  useEffect(() => {
    if (activeReportTab !== 'garages') {
      return undefined
    }

    return scheduleDebouncedRequest({
      delay: 0,
      request: (signal) => reportClient.getGarageReportQuickLists(auth.accessToken, signal),
      onStart: () => {
        setGarageQuickListsLoading(true)
        setGarageQuickListError(null)
      },
      onSuccess: (items) => {
        setGarageQuickLists(items)
        setGarageQuickListsLoading(false)
      },
      onError: (error) => {
        setGarageQuickListError(error instanceof Error ? error.message : 'Не удалось загрузить списки гаражей.')
        setGarageQuickListsLoading(false)
      },
    })
  }, [activeReportTab, auth.accessToken, reportClient])

  useEffect(() => {
    if (activeReportTab !== 'consolidated' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const consolidatedFilter = monthlyFilters.consolidated
        const sort = reportSorts.consolidated
        return reportClient.getConsolidatedReport(auth.accessToken, {
          monthFrom: getReportMonthStart(consolidatedFilter.monthFrom),
          monthTo: getReportMonthStart(consolidatedFilter.monthTo),
          limit: 120,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (loadedConsolidated) => {
        reportQueries.set(loadedConsolidated, currentReportQuery)
        setConsolidatedReport(loadedConsolidated)
      }, setConsolidatedReportLoading, setConsolidatedReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, monthlyFilters.consolidated, reportClient, reportQueries, reportReloadRevision, reportSorts.consolidated])

  useEffect(() => {
    if (activeReportTab !== 'fees' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const sort = reportSorts.fees
        return reportClient.getFeeReport(auth.accessToken, {
          feeEntryIds: selectedFeeEntryIds.length > 0 ? selectedFeeEntryIds : undefined,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setFeeReport(report)
        setFeeFilterOptions((current) => Array.from(new Map([
          ...current,
          ...report.summaryRows.map((row) => ({ value: row.incomeTypeId, label: row.name, description: row.goal })),
        ].map((option) => [option.value, option])).values()))
      }, setFeeReportLoading, setFeeReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, reportClient, reportQueries, reportReloadRevision, reportSorts.fees, selectedFeeEntryIds])

  useEffect(() => {
    if (activeReportTab !== 'garages' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const filter = monthlyFilters.garages
        const sort = reportSorts.garages
        return reportClient.getGarageReport(auth.accessToken, {
          monthFrom: getReportMonthStart(filter.monthFrom),
          monthTo: getReportMonthStart(filter.monthTo),
          garageIds: selectedGarageIds,
          groupAccruals: garageAccrualsGrouped,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setGarageReport(report)
      }, setGarageReportLoading, setGarageReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, garageAccrualsGrouped, monthlyFilters.garages, reportClient, reportQueries, reportReloadRevision, reportSorts.garages, selectedGarageIds])

  useEffect(() => {
    if (activeReportTab !== 'payouts' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const filter = monthlyFilters.payouts
        const supplierIds = selectedCounterpartyKeys.filter((key) => key.startsWith('supplier:')).map((key) => key.slice('supplier:'.length))
        const staffMemberIds = selectedCounterpartyKeys.filter((key) => key.startsWith('staff:')).map((key) => key.slice('staff:'.length))
        const sort = reportSorts.payouts
        return reportClient.getExpenseReport(auth.accessToken, {
          dateFrom: getReportMonthStart(filter.monthFrom),
          dateTo: getReportMonthEnd(filter.monthTo),
          supplierIds,
          staffMemberIds,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setPayoutReport(report)
      }, setPayoutReportLoading, setPayoutReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, monthlyFilters.payouts, reportClient, reportQueries, reportReloadRevision, reportSorts.payouts, selectedCounterpartyKeys])

  useEffect(() => {
    if (activeReportTab !== 'income' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const filter = dateFilters.income
        const sort = reportSorts.income
        return reportClient.getIncomeReport(auth.accessToken, {
          ...filter,
          garageIds: selectedIncomeGarageIds,
          rowMode: 'payments',
          groupPayments: incomePaymentsGrouped,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setIncomeReport(report)
      }, setIncomeReportLoading, setIncomeReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, dateFilters.income, incomePaymentsGrouped, reportClient, reportQueries, reportReloadRevision, reportSorts.income, selectedIncomeGarageIds])

  useEffect(() => {
    if (activeReportTab !== 'cashPayments' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const filter = dateFilters.cashPayments
        const sort = reportSorts.cashPayments
        return reportClient.getCashPaymentReport(auth.accessToken, {
          ...filter,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setCashPaymentReport(report)
      }, setCashPaymentReportLoading, setCashPaymentReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, dateFilters.cashPayments, reportClient, reportQueries, reportReloadRevision, reportSorts.cashPayments])

  useEffect(() => {
    if (activeReportTab !== 'bankDeposits' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const filter = dateFilters.bankDeposits
        const sort = reportSorts.bankDeposits
        return reportClient.getBankDepositReport(auth.accessToken, {
          ...filter,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setBankDepositReport(report)
      }, setBankDepositReportLoading, setBankDepositReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, dateFilters.bankDeposits, reportClient, reportQueries, reportReloadRevision, reportSorts.bankDeposits])

  useEffect(() => {
    if (activeReportTab !== 'funds' || reportPeriodError) {
      return
    }

    return scheduleReportLoad((signal) => {
        const filter = dateFilters.funds
        const sort = reportSorts.funds
        return reportClient.getFundChangeReport(auth.accessToken, {
          ...filter,
          fundIds: selectedFundIds,
          manualOnly: manualFundChangesOnly || undefined,
          offset: 0,
          limit: reportFullViewLimit,
          sortBy: sort?.field,
          sortDirection: sort?.direction,
        }, signal)
      }, (report) => {
        reportQueries.set(report, currentReportQuery)
        setFundChangeReport(report)
      }, setFundChangeReportLoading, setFundChangeReportError)
  }, [activeReportTab, auth.accessToken, currentReportQuery, reportPeriodError, dateFilters.funds, manualFundChangesOnly, reportClient, reportQueries, reportReloadRevision, reportSorts.funds, selectedFundIds])

  const feeVariationLabel = selectedFeeEntryIds.length === 0 ? 'Все сборы' : `Выбрано сборов: ${selectedFeeEntryIds.length}`

  async function downloadConsolidatedReport(extension: 'xlsx' | 'pdf') {
    const filter = monthlyFilters.consolidated
    const params = {
      monthFrom: getReportMonthStart(filter.monthFrom),
      monthTo: getReportMonthStart(filter.monthTo),
      sortBy: reportSorts.consolidated?.field,
      sortDirection: reportSorts.consolidated?.direction,
    }
    const exportKey = `consolidated-${extension}`
    setReportExporting(exportKey)
    try {
      const blob = extension === 'xlsx'
        ? await reportClient.exportConsolidatedReportXlsx(auth.accessToken, params)
        : await reportClient.exportConsolidatedReportPdf(auth.accessToken, params)
      downloadBlob(blob, buildReportFileName('consolidated', params.monthFrom, params.monthTo, extension))
      showToast(getReportExportSuccessMessage(extension))
    } catch (caught) {
      showToast(caught instanceof Error ? caught.message : 'Не удалось выгрузить отчет.', 'error')
    } finally {
      setReportExporting(null)
    }
  }

  async function downloadGarageReport(extension: 'xlsx' | 'pdf') {
    const filter = monthlyFilters.garages
    const params = {
      monthFrom: getReportMonthStart(filter.monthFrom),
      monthTo: getReportMonthStart(filter.monthTo),
      garageIds: selectedGarageIds,
      groupAccruals: garageAccrualsGrouped,
      sortBy: reportSorts.garages?.field,
      sortDirection: reportSorts.garages?.direction,
    }
    const exportKey = `garages-${extension}`
    setReportExporting(exportKey)
    try {
      const blob = extension === 'xlsx'
        ? await reportClient.exportGarageReportXlsx(auth.accessToken, params)
        : await reportClient.exportGarageReportPdf(auth.accessToken, params)
      downloadBlob(blob, buildReportFileName('garages', params.monthFrom, params.monthTo, extension))
      showToast(getReportExportSuccessMessage(extension))
    } catch (caught) {
      showToast(caught instanceof Error ? caught.message : 'Не удалось выгрузить отчет.', 'error')
    } finally {
      setReportExporting(null)
    }
  }

  function applyGarageQuickList(id: string) {
    setGarageQuickListError(null)
    setGarageQuickListMessage(null)
    setSelectedGarageQuickListId(id)
    if (!id) {
      setSelectedGarageIds([])
      return
    }

    const quickList = garageQuickLists.find((item) => item.id === id)
    if (!quickList) {
      setSelectedGarageQuickListId('')
      setSelectedGarageIds([])
      setGarageQuickListError('Выбранный быстрый список больше не существует.')
      return
    }

    const activeGarageIds = quickList.garages.filter((garage) => !garage.isArchived).map((garage) => garage.garageId)
    setGarageFilterOptions((current) => Array.from(new Map([
      ...current,
      ...quickList.garages.filter((garage) => !garage.isArchived).map((garage) => ({
        value: garage.garageId,
        label: `Гараж ${garage.garageNumber}`,
        description: garage.ownerName ?? 'Без владельца',
        rankingValue: garage.garageNumber,
      })),
    ].map((option) => [option.value, option])).values()))
    setSelectedGarageIds(activeGarageIds)
    if (activeGarageIds.length !== quickList.garages.length) {
      setGarageQuickListMessage('Удалённые гаражи пропущены при применении списка.')
    }
  }

  function openGarageQuickListCreate() {
    setGarageQuickListError(null)
    setGarageQuickListMessage(null)
    setGarageQuickListEditor({ id: null, name: '', garageIds: [...selectedGarageIds] })
  }

  function openGarageQuickListEdit() {
    const quickList = garageQuickLists.find((item) => item.id === selectedGarageQuickListId)
    if (!quickList) {
      return
    }

    setGarageQuickListError(null)
    setGarageQuickListMessage(null)
    setGarageQuickListEditor({ id: quickList.id, version: quickList.version, name: quickList.name, garageIds: [...selectedGarageIds] })
  }

  async function saveGarageQuickList() {
    if (!garageQuickListEditor) {
      return
    }

    const name = garageQuickListEditor.name.trim()
    if (!name) {
      setGarageQuickListError('Укажите название быстрого списка.')
      return
    }
    if (garageQuickListEditor.garageIds.length === 0) {
      setGarageQuickListError('Выберите хотя бы один гараж.')
      return
    }

    setGarageQuickListSaving(true)
    setGarageQuickListError(null)
    setGarageQuickListMessage(null)
    try {
      const request = { name, garageIds: garageQuickListEditor.garageIds, ...(garageQuickListEditor.id ? { version: garageQuickListEditor.version } : {}) }
      const saved = garageQuickListEditor.id
        ? await reportClient.updateGarageReportQuickList(auth.accessToken, garageQuickListEditor.id, request)
        : await reportClient.createGarageReportQuickList(auth.accessToken, request)
      setGarageQuickLists((current) => [...current.filter((item) => item.id !== saved.id), saved]
        .sort((left, right) => left.name.localeCompare(right.name, 'ru-RU')))
      setSelectedGarageQuickListId(saved.id)
      setSelectedGarageIds(saved.garages.filter((garage) => !garage.isArchived).map((garage) => garage.garageId))
      setGarageQuickListEditor(null)
      setGarageQuickListMessage(garageQuickListEditor.id ? 'Быстрый список обновлён.' : 'Быстрый список создан.')
    } catch (error) {
      setGarageQuickListError(error instanceof Error ? error.message : 'Не удалось сохранить список.')
    } finally {
      setGarageQuickListSaving(false)
    }
  }

  async function reloadGarageQuickList() {
    const id = garageQuickListEditor?.id ?? garageQuickListDeleteTarget?.id
    if (!id) return
    quickListReloadRef.current?.abort()
    const controller = new AbortController()
    quickListReloadRef.current = controller
    setGarageQuickListSaving(true)
    try {
      const items = await reportClient.getGarageReportQuickLists(auth.accessToken, controller.signal)
      if (controller.signal.aborted) return
      setGarageQuickLists(items)
      const current = items.find((item) => item.id === id)
      if (!current) {
        setGarageQuickListError('Список больше недоступен. Выберите другой.')
        return
      }
      const garageIds = current.garages.filter((garage) => !garage.isArchived).map((garage) => garage.garageId)
      setSelectedGarageIds(garageIds)
      if (garageQuickListEditor) {
        setGarageQuickListEditor({ id, version: current.version, name: current.name, garageIds })
      } else {
        setGarageQuickListDeleteTarget(current)
      }
      setGarageQuickListError(null)
    } catch (error) {
      if (!controller.signal.aborted) setGarageQuickListError(error instanceof Error ? error.message : 'Не удалось обновить список.')
    } finally {
      if (!controller.signal.aborted) setGarageQuickListSaving(false)
    }
  }

  async function deleteGarageQuickList() {
    if (!garageQuickListDeleteTarget) {
      return
    }
    const reason = garageQuickListDeleteReason.trim()
    if (actionCommentsRequired && !reason) {
      setGarageQuickListError('Укажите причину удаления быстрого списка.')
      return
    }

    setGarageQuickListSaving(true)
    setGarageQuickListError(null)
    setGarageQuickListMessage(null)
    try {
      await reportClient.deleteGarageReportQuickList(auth.accessToken, garageQuickListDeleteTarget.id, reason, garageQuickListDeleteTarget.version)
      setGarageQuickLists((current) => current.filter((item) => item.id !== garageQuickListDeleteTarget.id))
      if (selectedGarageQuickListId === garageQuickListDeleteTarget.id) {
        setSelectedGarageQuickListId('')
        setSelectedGarageIds([])
      }
      setGarageQuickListDeleteTarget(null)
      setGarageQuickListDeleteReason('')
      setGarageQuickListMessage('Быстрый список удалён.')
    } catch (error) {
      setGarageQuickListError(error instanceof Error ? error.message : 'Не удалось удалить список.')
    } finally {
      setGarageQuickListSaving(false)
    }
  }

  async function downloadPayoutReport(extension: 'xlsx' | 'pdf') {
    const filter = monthlyFilters.payouts
    const supplierIds = selectedCounterpartyKeys.filter((key) => key.startsWith('supplier:')).map((key) => key.slice('supplier:'.length))
    const staffMemberIds = selectedCounterpartyKeys.filter((key) => key.startsWith('staff:')).map((key) => key.slice('staff:'.length))
    const params = {
      dateFrom: getReportMonthStart(filter.monthFrom),
      dateTo: getReportMonthEnd(filter.monthTo),
      supplierIds,
      staffMemberIds,
      sortBy: reportSorts.payouts?.field,
      sortDirection: reportSorts.payouts?.direction,
    }
    const exportKey = `payouts-${extension}`
    setReportExporting(exportKey)
    try {
      const blob = extension === 'xlsx'
        ? await reportClient.exportExpenseReportXlsx(auth.accessToken, params)
        : await reportClient.exportExpenseReportPdf(auth.accessToken, params)
      downloadBlob(blob, buildReportFileName('expense', params.dateFrom, params.dateTo, extension))
      showToast(getReportExportSuccessMessage(extension))
    } catch (caught) {
      showToast(caught instanceof Error ? caught.message : 'Не удалось выгрузить отчет.', 'error')
    } finally {
      setReportExporting(null)
    }
  }

  async function downloadIncomeReport(extension: 'xlsx' | 'pdf') {
    const filter = dateFilters.income
    const params = {
      ...filter,
      garageIds: selectedIncomeGarageIds,
      rowMode: 'payments',
      groupPayments: incomePaymentsGrouped,
      sortBy: reportSorts.income?.field,
      sortDirection: reportSorts.income?.direction,
    }
    const exportKey = `income-${extension}`
    setReportExporting(exportKey)
    try {
      const blob = extension === 'xlsx'
        ? await reportClient.exportIncomeReportXlsx(auth.accessToken, params)
        : await reportClient.exportIncomeReportPdf(auth.accessToken, params)
      downloadBlob(blob, buildReportFileName('income', filter.dateFrom, filter.dateTo, extension))
      showToast(getReportExportSuccessMessage(extension))
    } catch (caught) {
      showToast(caught instanceof Error ? caught.message : 'Не удалось выгрузить отчет.', 'error')
    } finally {
      setReportExporting(null)
    }
  }

  async function downloadDatedReport(type: 'cashPayments' | 'bankDeposits' | 'funds', extension: 'xlsx' | 'pdf') {
    const filter = dateFilters[type]
    const sort = reportSorts[type]
    const params = { ...filter, fundIds: type === 'funds' ? selectedFundIds : undefined, manualOnly: type === 'funds' && manualFundChangesOnly ? true : undefined, sortBy: sort?.field, sortDirection: sort?.direction }
    const exportKey = `${type}-${extension}`
    setReportExporting(exportKey)
    try {
      const blob = type === 'funds'
        ? extension === 'xlsx'
          ? await reportClient.exportFundChangeReportXlsx(auth.accessToken, params)
          : await reportClient.exportFundChangeReportPdf(auth.accessToken, params)
        : type === 'cashPayments'
          ? extension === 'xlsx'
            ? await reportClient.exportCashPaymentReportXlsx(auth.accessToken, params)
            : await reportClient.exportCashPaymentReportPdf(auth.accessToken, params)
          : extension === 'xlsx'
            ? await reportClient.exportBankDepositReportXlsx(auth.accessToken, params)
            : await reportClient.exportBankDepositReportPdf(auth.accessToken, params)
      const reportType = type === 'funds' ? 'fund-changes' : type === 'cashPayments' ? 'cash-payments' : 'bank-deposits'
      downloadBlob(blob, buildReportFileName(reportType, filter.dateFrom, filter.dateTo, extension))
      showToast(getReportExportSuccessMessage(extension))
    } catch (caught) {
      showToast(caught instanceof Error ? caught.message : 'Не удалось выгрузить отчет.', 'error')
    } finally {
      setReportExporting(null)
    }
  }

  async function downloadFeeReport(extension: 'xlsx' | 'pdf') {
    const exportKey = `fees-${extension}`
    const params = { feeEntryIds: selectedFeeEntryIds.length > 0 ? selectedFeeEntryIds : undefined, sortBy: reportSorts.fees?.field, sortDirection: reportSorts.fees?.direction }
    setReportExporting(exportKey)
    try {
      const blob = extension === 'xlsx'
        ? await reportClient.exportFeeReportXlsx(auth.accessToken, params)
        : await reportClient.exportFeeReportPdf(auth.accessToken, params)
      downloadBlob(blob, buildSnapshotReportFileName('fees', extension))
      showToast(getReportExportSuccessMessage(extension))
    } catch (caught) {
      showToast(caught instanceof Error ? caught.message : 'Не удалось выгрузить отчет.', 'error')
    } finally {
      setReportExporting(null)
    }
  }

  function getReportView<T extends object>(report: T | null, loading: boolean, error: string | null) {
    const data = report && reportQueries.get(report) === currentReportQuery ? report : null
    return [data, !data && !error && !reportPeriodError, loading && !!data] as const
  }

  function renderReportError(error: string | null, loading: boolean) {
    return !reportPeriodError && error ? <AsyncErrorState message={error} onRetry={() => setReportReloadRevision((value) => value + 1)} retrying={loading} /> : null
  }
  function renderReportExports(key: string, onExport: (extension: 'xlsx' | 'pdf') => Promise<void>) {
    return (['xlsx', 'pdf'] as const).map((extension) => {
      const label = "Скачать " + extension.toUpperCase()
      const Icon = extension === 'xlsx' ? FileSpreadsheet : FileText
      const isExporting = reportExporting === `${key}-${extension}`
      return (
        <button key={extension} className={`secondary-button report-export-button report-export-button--${extension}`} type="button" aria-label={label} aria-busy={isExporting} title={label} disabled={reportExporting !== null || Boolean(reportPeriodError)} onClick={() => void onExport(extension)}>
          {isExporting ? <LoaderCircle className="report-export-button__spinner" size={19} aria-hidden="true" /> : <Icon size={19} strokeWidth={2.1} aria-hidden="true" />}
        </button>
      )
    })
  }
  function renderPeriodFilter(key: ReportMonthlyFilterKey | ReportDateFilterKey, labels: { from: string; to: string; extra?: ReactNode; actions?: ReactNode }) {
    const month = monthlyFilters[key as ReportMonthlyFilterKey]
    const date = dateFilters[key as ReportDateFilterKey]
    const mode = month ? 'month' : 'date'
    const from = month ? month.monthFrom : date.dateFrom
    const to = month ? month.monthTo : date.dateTo
    function updateRange(from: string, to: string) {
      if (month) setMonthlyFilters((current) => ({ ...current, [key]: { monthFrom: from, monthTo: to } }))
      else setDateFilters((current) => ({ ...current, [key]: { dateFrom: from, dateTo: to } }))
    }
    return (
      <div className="report-workbook-filter" aria-label={`Фильтры отчета ${labels.from}`}>
        <div className="report-workbook-filter__fields">
          {(['from', 'to'] as const).map((bound) => (
            <label className={`report-period-field report-period-field--${mode}`} key={bound}>
              <span>{labels[bound]}</span>
              <LocalizedDatePicker ariaLabel={labels[bound]} mode={mode} value={bound === 'from' ? from : to} aria-invalid={!(bound === 'from' ? from : to) || Boolean(to && from > to)} onChange={(value) => updateRange(bound === 'from' ? value : from, bound === 'to' ? value : to)} required />
            </label>
          ))}
          <ReportPeriodQuickSelect mode={mode} valueFrom={from} valueTo={to} referenceDate={today} onSelect={(range) => updateRange(month ? range.monthFrom : range.dateFrom, month ? range.monthTo : range.dateTo)} />
        </div>
        {labels.actions ? <div className="report-workbook-filter__actions" role="group" aria-label="Действия с отчетом">{labels.actions}</div> : null}
        {labels.extra ? <div className="report-workbook-filter__extra">{labels.extra}</div> : null}
      </div>
    )
  }
  function updateReportSort(tab: ReportWorkbookTab, field: string) {
    setReportSorts((current) => ({ ...current, [tab]: advanceReportSort(current[tab], field) ?? undefined }))
  }

  function clearReportSort(tab: ReportWorkbookTab) {
    setReportSorts((current) => ({ ...current, [tab]: undefined }))
  }

  function renderReportTable(
    ariaLabel: string,
    columns: Array<string | ReportColumn>,
    rows: Array<Array<ReactNode>>,
    footer?: Array<ReactNode>,
    sortOptions?: { tab: ReportWorkbookTab; disabled?: boolean; totalCount?: number },
    emptyMessage?: string,
    groupStartRows?: ReadonlySet<number>,
  ) {
    if (reportPeriodError) return null
    const normalizedColumns = columns.map((column) => typeof column === 'string' ? { label: column } : column)
    const sort = sortOptions ? reportSorts[sortOptions.tab] : undefined
    const sortLabel = normalizedColumns.find((column) => column.sortField === sort?.field)?.label
    return (
      <>
        {sortOptions?.totalCount !== undefined && sortOptions.totalCount > rows.length ? (
          <p className="report-workbook-limit-notice" role="status">
            Показаны первые {rows.length} из {sortOptions.totalCount} строк. Уточните период или фильтр, чтобы увидеть весь результат без перегрузки страницы.
          </p>
        ) : null}
        {sortOptions ? (
          <div className="report-sort-status">
            <span role="status" aria-live="polite">{sort && sortLabel ? `Сортировка: ${sortLabel}, ${sort.direction === 'asc' ? 'по возрастанию' : 'по убыванию'}` : 'Сортировка: по умолчанию'}</span>
            <button className="link-button" type="button" disabled={!sort || sortOptions.disabled} onClick={() => clearReportSort(sortOptions.tab)}>Сбросить сортировку</button>
          </div>
        ) : null}
        <div className={`report-workbook-table${ariaLabel === 'Отчет по поступлениям' ? ' report-workbook-table--income' : ''}`} role="table" aria-label={ariaLabel}>
          <div className="report-workbook-row report-workbook-row--header" role="row" style={{ '--report-columns': normalizedColumns.length } as CSSProperties}>
            {normalizedColumns.map((column, columnIndex) => {
              const isActive = Boolean(column.sortField && sort?.field === column.sortField)
              const ariaSort = column.sortField ? isActive ? sort?.direction === 'asc' ? 'ascending' : 'descending' : 'none' : undefined
              return (
                <span role="columnheader" aria-sort={ariaSort} key={`${column.label}-${columnIndex}`}>
                  {column.sortField && sortOptions ? (
                    <button
                      className="link-button report-sort-button"
                      type="button"
                      disabled={sortOptions.disabled}
                      aria-label={`Сортировать ${column.label}: ${isActive ? sort?.direction === 'asc' ? 'сейчас по возрастанию' : 'сейчас по убыванию' : 'сейчас по умолчанию'}`}
                      onClick={() => updateReportSort(sortOptions.tab, column.sortField!)}
                    >
                      <span>{column.label}</span>
                      <span className="report-sort-direction" aria-hidden="true">{isActive ? sort?.direction === 'asc' ? '↑' : '↓' : '↕'}</span>
                    </button>
                  ) : column.label}
                </span>
              )
            })}
          </div>
          {rows.map((row, rowIndex) => (
            <div className={groupStartRows?.has(rowIndex) ? 'report-workbook-row report-workbook-row--group-start' : 'report-workbook-row'} role="row" style={{ '--report-columns': normalizedColumns.length } as CSSProperties} key={`${ariaLabel}-${rowIndex}`}>
              {row.map((cell, cellIndex) => <span role="cell" key={`${ariaLabel}-${rowIndex}-${cellIndex}`}>{cell}</span>)}
            </div>
          ))}
          {rows.length === 0 && emptyMessage ? (
            <div className="report-workbook-row report-workbook-row--empty" role="row" style={{ '--report-columns': normalizedColumns.length } as CSSProperties}>
              <div className="report-workbook-empty-cell" role="cell">
                <EmptyState className="report-workbook-empty-state">{emptyMessage}</EmptyState>
              </div>
            </div>
          ) : null}
          {footer ? (
            <div className="report-workbook-row report-workbook-row--footer" role="row" style={{ '--report-columns': normalizedColumns.length } as CSSProperties}>
              {footer.map((cell, cellIndex) => <span role="cell" key={`${ariaLabel}-footer-${cellIndex}`}>{cell}</span>)}
            </div>
          ) : null}
        </div>
      </>
    )
  }

  function renderActiveReport() {
    if (activeReportTab === 'dailyServices' || activeReportTab === 'serviceDebt') return <ReportWorkbookSheet title={activeReportTab === 'serviceDebt' ? 'Задолженность' : 'Оплата по услугам'}><ServiceReportPanel key={`${activeReportTab}-${auth.accessToken}`} kind={activeReportTab === 'serviceDebt' ? 'debt' : 'payments'} accessToken={auth.accessToken} canRead={auth.user.permissions.includes('reports.read')} dictionaryClient={dictionaryClient} initialQuery={activeReportTab === 'serviceDebt' ? serviceDebtQuery : servicePaymentQuery} onQueryChange={activeReportTab === 'serviceDebt' ? setServiceDebtQuery : setServicePaymentQuery} initialSelectedGarage={activeReportTab === 'serviceDebt' ? debtSelectedGarage : paymentSelectedGarage} onSelectedGarageChange={activeReportTab === 'serviceDebt' ? setDebtSelectedGarage : setPaymentSelectedGarage} /></ReportWorkbookSheet>
    if (activeReportTab === 'consolidated') {
      const [report, primaryLoading, refreshing] = getReportView(consolidatedReport, consolidatedReportLoading, consolidatedReportError)
      const monthStartRows = new Set<number>()
      let rowOffset = 0
      const reportRows = (report?.monthlyRows ?? []).flatMap((month) => {
        if (rowOffset > 0) monthStartRows.add(rowOffset)
        const flows = month.serviceRows ?? [
          ...(month.incomeBreakdown ?? []).map((row) => ({ serviceName: row.name, income: row.amount, expense: null })),
          ...(month.expenseBreakdown ?? []).map((row) => ({ serviceName: row.name, income: null, expense: row.amount })),
        ]
        const detailCount = flows.length
        rowOffset += detailCount + 1
        const details = flows.map((flow, index) => [
          index === 0 ? formatMonth(month.accountingMonth) : '',
          flow.income === null ? '' : formatMoney(flow.income),
          flow.serviceName,
          flow.expense === null ? '' : formatMoney(flow.expense),
          '',
          '',
          '',
        ])
        return [
          ...details,
          [
            detailCount === 0 ? formatMonth(month.accountingMonth) : '',
            formatMoney(month.incomeTotal),
            'ИТОГО',
            formatMoney(month.expenseTotal),
            formatMoney(month.incomeTotal - month.expenseTotal),
            formatMoney(month.bankBalanceOpening),
            formatMoney(month.bankBalanceClosing),
          ],
        ]
      })
      return (
        <ReportWorkbookSheet title="Консолидированный отчёт">
          {renderPeriodFilter('consolidated', {
            from: 'Месяц с',
            to: 'Месяц по',
            actions: renderReportExports('consolidated', downloadConsolidatedReport),
          })}
          <p className="report-workbook-comment" role="note">
            Поступления и выплаты относятся к месяцу фактической оплаты.
          </p>
          {renderReportLoadingState(primaryLoading, refreshing)}
          {renderReportError(consolidatedReportError, consolidatedReportLoading)}
          {renderReportTable(
            'Консолидированный отчет',
            [{ label: 'Месяц', sortField: 'accountingMonth' }, 'Поступления', 'Услуга', 'Выплаты', 'Разница', 'Остаток по счёту — На начало месяца', 'Остаток по счёту — На конец месяца'],
            reportRows,
            undefined,
            { tab: 'consolidated', disabled: consolidatedReportLoading },
            primaryLoading || consolidatedReportError ? undefined : 'Данных за период нет',
            monthStartRows,
          )}
        </ReportWorkbookSheet>
      )
    }

    if (activeReportTab === 'garages') {
      const [report, primaryLoading, refreshing] = getReportView(garageReport, garageReportLoading, garageReportError)
      const garageReportColumns: ReportColumn[] = garageAccrualsGrouped
        ? [{ label: 'Месяц', sortField: 'accountingMonth' }, { label: 'Гараж', sortField: 'garageNumber' }, { label: 'Начисления', sortField: 'accrualAmount' }, { label: 'Поступления', sortField: 'incomeAmount' }, { label: 'Разница', sortField: 'difference' }]
        : [{ label: 'Месяц', sortField: 'accountingMonth' }, { label: 'Гараж', sortField: 'garageNumber' }, { label: 'Услуга', sortField: 'incomeTypeName' }, { label: 'Начисления', sortField: 'accrualAmount' }, { label: 'Поступления', sortField: 'incomeAmount' }, { label: 'Разница', sortField: 'difference' }]
      const reportRows = report?.rows.map((row) => garageAccrualsGrouped
        ? [
          formatMonth(row.accountingMonth),
          row.garageNumber,
          formatMoney(row.accrualAmount),
          formatMoney(row.incomeAmount),
          formatMoney(row.difference),
        ]
        : [
          formatMonth(row.accountingMonth),
          row.garageNumber,
          row.incomeTypeName,
          formatMoney(row.accrualAmount),
          formatMoney(row.incomeAmount),
          formatMoney(row.difference),
        ]) ?? []
      const garageReportFooter = report
        ? garageAccrualsGrouped
          ? ['ИТОГО', '', formatMoney(report.accrualTotal), formatMoney(report.incomeTotal), formatMoney(report.difference)]
          : ['ИТОГО', '', '', formatMoney(report.accrualTotal), formatMoney(report.incomeTotal), formatMoney(report.difference)]
        : undefined
      return (
        <ReportWorkbookSheet title="Отчёт по гаражам">
          {renderPeriodFilter('garages', {
            from: 'Месяц с',
            to: 'Месяц по',
            actions: (
              <>
                <button
                  className="secondary-button report-group-button"
                  type="button"
                  aria-pressed={garageAccrualsGrouped}
                  disabled={garageReportLoading}
                  onClick={() => {
                    setGarageAccrualsGrouped((current) => !current)
                  }}
                >
                  {garageAccrualsGrouped ? 'Разгруппировать начисления' : 'Сгруппировать начисления'}
                </button>
                {renderReportExports('garages', downloadGarageReport)}
              </>
            ),
            extra: (
              <details className="report-garage-filter-disclosure" ref={garageFiltersRef} open={garageFiltersOpen}>
                <summary
                  className="ghost-button report-garage-filter-toggle"
                  role="button"
                  aria-controls="garage-report-personal-filters"
                  aria-expanded={garageFiltersOpen}
                  onClick={(event) => {
                    event.preventDefault()
                    setGarageFiltersOpen((current) => !current)
                  }}
                  onKeyDown={(event) => {
                    if (event.key === 'Enter' || event.key === ' ') {
                      event.preventDefault()
                      setGarageFiltersOpen((current) => !current)
                    }
                  }}
                >
                  Гаражи и личные фильтры
                </summary>
                <div
                  id="garage-report-personal-filters"
                  className="localized-date-picker__popover report-garage-filter-panel"
                  role="region"
                  aria-label="Гаражи и личные фильтры отчёта"
                  onPointerUp={({ currentTarget }) => {
                    try {
                      if (currentTarget.offsetWidth > 0 && currentTarget.offsetHeight > 0) {
                        window.localStorage.setItem(garageFilterPanelStorageKey, JSON.stringify(normalizeGarageFilterPanelSize({ width: currentTarget.offsetWidth, height: currentTarget.offsetHeight })))
                      }
                    } catch { /* Локальная настройка не влияет на отчёт. */ }
                  }}
                  style={{
                    '--report-garage-filter-panel-width': `${garageFilterPanelSize.width}px`,
                    '--report-garage-filter-panel-height': `${garageFilterPanelSize.height}px`,
                  } as CSSProperties}
                >
                    <div className="report-garage-filter-actions">
                      <button className="link-button" type="button" onClick={closeGarageFilters}>
                        Свернуть фильтры
                      </button>
                    </div>
                    <div className="report-garage-quick-lists" aria-label="Быстрые списки гаражей">
                      <label>
                        <span>Личный список</span>
                        <SelectControl
                          aria-label="Быстрый список гаражей"
                          value={selectedGarageQuickListId}
                          options={[
                            { value: '', label: 'Все гаражи' },
                            ...garageQuickLists.map((item) => ({
                              value: item.id,
                              label: `${item.name} (${item.garages.filter((garage) => !garage.isArchived).length})`,
                            })),
                          ]}
                          disabled={garageQuickListsLoading}
                          maxVisibleOptions={8}
                          onChange={applyGarageQuickList}
                        />
                      </label>
                      <div className="report-garage-quick-list-actions" role="group" aria-label="Действия с быстрыми списками гаражей">
                        <button
                          className="secondary-button"
                          type="button"
                          aria-pressed={selectedGarageIds.length === 0}
                          onClick={() => applyGarageQuickList('')}
                        >
                          Все
                        </button>
                        <button
                          className="secondary-button create-action-button"
                          type="button"
                          disabled={garageQuickListsLoading}
                          onClick={openGarageQuickListCreate}
                        >
                          <FileSpreadsheet size={16} aria-hidden="true" />
                          Создать список
                        </button>
                        {selectedGarageQuickListId ? (
                          <>
                            <button className="ghost-button" type="button" onClick={openGarageQuickListEdit}>
                              <Pencil size={15} aria-hidden="true" />
                              Изменить
                            </button>
                            <button
                              className="ghost-button danger-quiet-button"
                              type="button"
                              onClick={() => {
                                setGarageQuickListDeleteReason('')
                                setGarageQuickListError(null)
                                setGarageQuickListDeleteTarget(garageQuickLists.find((item) => item.id === selectedGarageQuickListId) ?? null)
                              }}
                            >
                              <Trash2 size={15} aria-hidden="true" />
                              Удалить
                            </button>
                          </>
                        ) : null}
                      </div>
                      {garageQuickListMessage ? <p className="form-success" role="status">{garageQuickListMessage}</p> : null}
                      {garageQuickListError
                        && garageQuickListError !== garageReportError
                        && !garageQuickListEditor
                        && !garageQuickListDeleteTarget
                        ? <FormError>{garageQuickListError}</FormError>
                        : null}
                    </div>
                    <ReportCheckboxMultiSelect
                      key="garage-report-filter"
                      label="Гаражи"
                      ariaLabel="Гаражи"
                      allLabel="Все гаражи"
                      placeholder="Номер гаража или ФИО"
                      resultsAriaLabel="Найденные гаражи отчёта"
                      selectedAriaLabel="Выбранные гаражи отчёта"
                      options={garageFilterOptions}
                      loadOptions={loadGarageFilterOptions}
                      selectedValues={selectedGarageIds}
                      openOnFocus
                      onChange={(values) => {
                        setSelectedGarageQuickListId('')
                        setGarageQuickListMessage(null)
                        setGarageQuickListError(null)
                        setSelectedGarageIds(values)
                      }}
                    />
                </div>
              </details>
            ),
          })}
          <p className="report-workbook-comment" role="note">
            Начисления и поступления сопоставлены по месяцу, гаражу и услуге. Разница = начисления − поступления. Группировка объединяет услуги в одну строку по гаражу и месяцу.
          </p>
          {renderReportLoadingState(primaryLoading, refreshing)}
          {renderReportError(garageReportError, garageReportLoading)}
          <div className="report-workbook-summary-row">
            <span><strong>ИТОГО начислений</strong><b>{formatReportAmount(report?.accrualTotal)}</b></span>
            <span><strong>ИТОГО поступлений</strong><b>{formatReportAmount(report?.incomeTotal)}</b></span>
            <span><strong>Разница</strong><b>{formatReportAmount(report?.difference)}</b></span>
          </div>
          {renderReportTable(
            'Отчет по гаражам',
            garageReportColumns,
            reportRows,
            garageReportFooter,
            { tab: 'garages', disabled: garageReportLoading, totalCount: report?.rowCount },
            primaryLoading || garageReportError ? undefined : 'Данных за период нет',
          )}
        </ReportWorkbookSheet>
      )
    }

    if (activeReportTab === 'payouts') {
      const [report, primaryLoading, refreshing] = getReportView(payoutReport, payoutReportLoading, payoutReportError)
      const reportRows = report?.rows.map((row) => [
        formatMonth(row.accountingMonth),
        row.firstPaymentDate && row.lastPaymentDate && row.firstPaymentDate !== row.lastPaymentDate
          ? `${formatDateOnly(row.firstPaymentDate)} – ${formatDateOnly(row.lastPaymentDate)}`
          : formatDateOnly(row.firstPaymentDate ?? ''),
        row.expenseTypeName,
        row.supplierName,
        formatMoney(row.accrualAmount),
        formatMoney(row.expenseAmount),
        formatMoney(row.difference),
      ]) ?? []
      return (
        <ReportWorkbookSheet title="Отчёт по выплатам">
          {renderPeriodFilter('payouts', {
            from: 'Месяц с',
            to: 'Месяц по',
            actions: renderReportExports('payouts', downloadPayoutReport),
            extra: (
              <ReportCheckboxMultiSelect
                key="payout-report-filter"
                label="Поставщики/сотрудники"
                ariaLabel="Поставщики или сотрудники"
                allLabel="Все поставщики и сотрудники"
                placeholder="Введите поставщика или сотрудника"
                resultsAriaLabel="Найденные поставщики и сотрудники отчёта"
                selectedAriaLabel="Выбранные поставщики и сотрудники отчёта"
                options={counterpartyFilterOptions}
                loadOptions={loadCounterpartyFilterOptions}
                selectedValues={selectedCounterpartyKeys}
                onChange={setSelectedCounterpartyKeys}
              />
            ),
          })}
          {renderReportLoadingState(primaryLoading, refreshing)}
          <p className="report-workbook-comment" role="note">
            Период фильтрует начисления по месяцу учёта, а выплаты — по дате перечисления.
            Поэтому здесь может появиться выплата за предыдущий месяц. Диапазон дат показывает первую и последнюю выплаты в строке.
          </p>
          {renderReportError(payoutReportError, payoutReportLoading)}
          <div className="report-workbook-summary-row">
            <span><strong>ИТОГО начислений</strong><b>{formatReportAmount(report?.accrualTotal)}</b></span>
            <span><strong>ИТОГО выплат</strong><b>{formatReportAmount(report?.expenseTotal)}</b></span>
            <span><strong>Разница</strong><b>{formatReportAmount(report?.difference)}</b></span>
          </div>
          {renderReportTable(
            'Отчет по выплатам',
            [{ label: 'Месяц учёта', sortField: 'accountingMonth' }, 'Даты выплат', { label: 'Услуга', sortField: 'expenseTypeName' }, { label: 'Поставщик/сотрудник', sortField: 'supplierName' }, { label: 'Начисления', sortField: 'accrualAmount' }, { label: 'Выплаты', sortField: 'expenseAmount' }, { label: 'Разница', sortField: 'difference' }],
            reportRows,
            report ? ['ИТОГО', '', '', '', formatMoney(report.accrualTotal), formatMoney(report.expenseTotal), formatMoney(report.difference)] : undefined,
            { tab: 'payouts', disabled: payoutReportLoading, totalCount: report?.rowCount },
            primaryLoading || payoutReportError ? undefined : 'Данных за период нет',
          )}
        </ReportWorkbookSheet>
      )
    }

    if (activeReportTab === 'income') {
      const [report, primaryLoading, refreshing] = getReportView(incomeReport, incomeReportLoading, incomeReportError)
      const incomeRows = report?.rows.filter((row) => row.rowType === 'payments').map((row) => [
        row.garageNumber,
        formatDateOnly(row.date),
        formatMoney(row.incomeAmount),
        row.incomeTypeName,
        row.debtAfterPayment === null || row.debtAfterPayment === undefined ? '' : formatMoney(row.debtAfterPayment),
      ]) ?? []
      return (
        <ReportWorkbookSheet title="Отчет по поступлениям">
          {renderPeriodFilter('income', {
            from: 'С',
            to: 'По',
            actions: (
              <>
                <button
                  className="secondary-button report-group-button"
                  type="button"
                  aria-pressed={incomePaymentsGrouped}
                  disabled={incomeReportLoading}
                  onClick={() => {
                    setIncomePaymentsGrouped((current) => !current)
                  }}
                >
                  {incomePaymentsGrouped ? 'Показать отдельные платежи' : 'Сгруппировать платежи'}
                </button>
                {renderReportExports('income', downloadIncomeReport)}
              </>
            ),
            extra: (
              <ReportCheckboxMultiSelect
                key="income-report-filter"
                label="Гаражи"
                ariaLabel="Гаражи по поступлениям"
                allLabel="Все гаражи"
                placeholder="Введите номер гаража или ФИО владельца"
                resultsAriaLabel="Найденные гаражи отчёта по поступлениям"
                selectedAriaLabel="Выбранные гаражи отчёта по поступлениям"
                options={garageFilterOptions}
                loadOptions={loadGarageFilterOptions}
                selectedValues={selectedIncomeGarageIds}
                onChange={setSelectedIncomeGarageIds}
              />
            ),
          })}
          <p className="report-workbook-comment" role="note">
            По умолчанию части одной квитанции или полной оплаты, в том числе сохранённой ранее, объединены. В режиме отдельных платежей каждая операция показана собственной строкой.
            <br />
            Остаток долга после платежа — это начальный долг гаража плюс начисления до конца месяца учёта платежа
            минус все поступления по гаражу до этой операции включительно. Отрицательный остаток означает переплату.
          </p>
          {renderReportLoadingState(primaryLoading, refreshing)}
          {renderReportError(incomeReportError, incomeReportLoading)}
          {renderReportTotal('ИТОГО поступлений', report?.incomeTotal)}
          {renderReportTable(
            'Отчет по поступлениям',
            [{ label: 'Гараж', sortField: 'garageNumber' }, { label: 'Дата', sortField: 'date' }, { label: 'Сумма платежа', sortField: 'incomeAmount' }, { label: 'Назначение платежа', sortField: 'incomeTypeName' }, { label: 'Остаток долга после платежа', sortField: 'debt' }],
            incomeRows,
            report ? ['ИТОГО', '', formatMoney(report.incomeTotal), '', ''] : undefined,
            { tab: 'income', disabled: incomeReportLoading, totalCount: report?.rowCount },
            primaryLoading || incomeReportError ? undefined : 'Данных за период нет',
          )}
        </ReportWorkbookSheet>
      )
    }

    if (activeReportTab === 'cashPayments') {
      const [report, primaryLoading, refreshing] = getReportView(cashPaymentReport, cashPaymentReportLoading, cashPaymentReportError)
      const cashRows = report?.rows.map((row) => [
        formatDateOnly(row.date),
        formatMoney(row.amount),
        row.hasReceipt ? 'Да' : 'Нет',
        row.purpose,
        row.comment ?? '',
      ]) ?? []
      return (
        <ReportWorkbookSheet title="Отчёт по оплатам из кассы">
          {renderPeriodFilter('cashPayments', { from: 'С', to: 'По', actions: renderReportExports('cashPayments', (extension) => downloadDatedReport('cashPayments', extension)) })}
          {renderReportLoadingState(primaryLoading, refreshing)}
          {renderReportError(cashPaymentReportError, cashPaymentReportLoading)}
          {renderReportTotal('ИТОГО оплачено', report?.total)}
          {renderReportTable(
            'Отчет по оплатам из кассы',
            [{ label: 'Дата', sortField: 'date' }, { label: 'Сумма', sortField: 'amount' }, { label: 'Наличие чека', sortField: 'hasReceipt' }, { label: 'Назначение', sortField: 'purpose' }, 'Комментарий'],
            cashRows,
            report ? ['ИТОГО', formatMoney(report.total), '', '', formatCount(report.rowCount, 'операция', 'операции', 'операций')] : undefined,
            { tab: 'cashPayments', disabled: cashPaymentReportLoading, totalCount: report?.rowCount },
            primaryLoading || cashPaymentReportError ? undefined : 'Операций за период нет',
          )}
        </ReportWorkbookSheet>
      )
    }

    if (activeReportTab === 'bankDeposits') {
      const [report, primaryLoading, refreshing] = getReportView(bankDepositReport, bankDepositReportLoading, bankDepositReportError)
      const bankRows = report?.rows.map((row) => [
        formatDateOnly(row.date),
        formatMoney(row.amount),
        row.comment || '',
      ]) ?? []
      return (
        <ReportWorkbookSheet title="Отчёт по сдаче кассы в банк">
          {renderPeriodFilter('bankDeposits', { from: 'С', to: 'По', actions: renderReportExports('bankDeposits', (extension) => downloadDatedReport('bankDeposits', extension)) })}
          {renderReportLoadingState(primaryLoading, refreshing)}
          {renderReportError(bankDepositReportError, bankDepositReportLoading)}
          {renderReportTotal('ИТОГО сдано в банк', report?.total)}
          {renderReportTable(
            'Отчет по сдаче кассы в банк',
            [{ label: 'Дата', sortField: 'date' }, { label: 'Сумма', sortField: 'amount' }, { label: 'Комментарий', sortField: 'comment' }],
            bankRows,
            report ? ['ИТОГО', formatMoney(report.total), formatCount(report.rowCount, 'операция', 'операции', 'операций')] : undefined,
            { tab: 'bankDeposits', disabled: bankDepositReportLoading, totalCount: report?.rowCount },
            primaryLoading || bankDepositReportError ? undefined : 'Операций за период нет',
          )}
        </ReportWorkbookSheet>
      )
    }

    if (activeReportTab === 'fees') {
      const [report, primaryLoading, refreshing] = getReportView(feeReport, feeReportLoading, feeReportError)
      const summaryRows = (report?.summaryRows ?? []).map((row) => [
        <button
          className="link-button"
          type="button"
          aria-label={`Открыть детализацию сбора ${row.name}`}
          onClick={() => {
            setFeeDetailOrigin((origin) => origin ?? { selectedIds: selectedFeeEntryIds, showGarages: feeDebtorsVisible, mode: feeDetailMode })
            setSelectedFeeEntryIds([row.incomeTypeId])
            setFeeDebtorsVisible(true)
            setFeeDetailMode('all')
          }}
        >
          {row.name}
        </button>,
        row.goal,
        formatMoney(row.feeAmount),
        formatMoney(row.collected),
      ])
      const feeDetailRows = (feeDetailMode === 'debtors'
        ? report?.garageRows.filter((row) => row.debt > 0)
        : report?.garageRows) ?? []
      const feeDetailTableRows = feeDetailRows.map((row) => [
        row.garageNumber,
        row.ownerName ?? '',
        formatMoney(row.accrued),
        formatMoney(row.paid),
        row.lastPaymentDate ? formatDateOnly(row.lastPaymentDate) : '',
        formatMoney(row.debt),
      ])
      const feeDetailTableName = feeDetailMode === 'debtors' ? 'Должники по сбору' : 'Гаражи по сбору'
      return (
          <ReportWorkbookSheet title="Отчёт по сборам">
          {renderReportLoadingState(primaryLoading, refreshing)}
          {renderReportError(feeReportError, feeReportLoading)}
          <div className="report-workbook-filter report-workbook-filter--single" aria-label="Фильтры отчета по сборам">
            <div className="report-workbook-filter__fields">
              <ReportCheckboxMultiSelect
                key="fee-report-filter"
                label="Вариации сборов"
                ariaLabel="Вариации сборов"
                allLabel="Все сборы"
                placeholder="Выберите сборы"
                resultsAriaLabel="Доступные вариации сборов"
                selectedAriaLabel="Выбранные вариации сборов"
                options={feeFilterOptions}
                selectedValues={selectedFeeEntryIds}
                openOnFocus
                actions={(
                  <div className="report-workbook-filter__actions" role="group" aria-label="Действия с отчетом">
                    {renderReportExports('fees', downloadFeeReport)}
                  </div>
                )}
                onChange={setSelectedFeeEntryIds}
              />
            </div>
          </div>
          <div className="report-workbook-split">
            {renderReportTable(
              'Отчет по сборам',
              ['Наименование', 'Цель', 'Сумма сбора', 'Собрано'],
              summaryRows,
              report ? ['ИТОГО', '', formatMoney(report.accruedTotal), formatMoney(report.collectedTotal)] : undefined,
              undefined,
              primaryLoading || feeReportError ? undefined : 'Данных по сбору нет',
            )}
            <div className="report-workbook-side-summary" aria-label="Детализация сбора">
              {feeDetailOrigin ? (
                <button className="link-button" type="button" onClick={() => {
                  setSelectedFeeEntryIds(feeDetailOrigin.selectedIds)
                  setFeeDebtorsVisible(feeDetailOrigin.showGarages)
                  setFeeDetailMode(feeDetailOrigin.mode)
                  setFeeDetailOrigin(null)
                }}>
                  Назад к отчёту по сборам
                </button>
              ) : null}
              {feeReportError && report ? <p className="form-hint">Итоги не обновлены.</p> : null}
              {primaryLoading ? <LoadingSkeleton label="Загружаем итоги сбора" rows={3} /> : (
                <dl>
                  {[report?.variation ?? feeVariationLabel, 'Собрано', 'Задолженность'].map((label, index) => (
                    <div key={index}><dt>{label}</dt><dd>{formatReportAmount(report ? [report.accruedTotal, report.collectedTotal, report.debtTotal][index] : undefined)}</dd></div>
                  ))}
                </dl>
              )}
              <button
                aria-controls="fee-debtors-report"
                aria-expanded={feeDebtorsVisible}
                className="link-button"
                type="button"
                onClick={() => setFeeDebtorsVisible((value) => !value)}
              >
                {feeDebtorsVisible ? 'Скрыть должников' : 'Показать должников'}
              </button>
              {feeDebtorsVisible ? (
                <div id="fee-debtors-report">
                  <div className="report-workbook-toolbar" role="group" aria-label="Режим детализации сбора">
                    <button className="secondary-button" type="button" aria-pressed={feeDetailMode === 'debtors'} onClick={() => setFeeDetailMode('debtors')}>
                      Только должники
                    </button>
                    <button className="secondary-button" type="button" aria-pressed={feeDetailMode === 'all'} onClick={() => setFeeDetailMode('all')}>
                      Все гаражи
                    </button>
                  </div>
                  {renderReportTable(
                    feeDetailTableName,
                    [{ label: 'Гараж', sortField: 'garageNumber' }, { label: 'Владелец', sortField: 'ownerName' }, { label: 'Начислено', sortField: 'accrued' }, { label: 'Оплачено', sortField: 'paid' }, { label: 'Дата', sortField: 'lastPaymentDate' }, { label: 'Задолженность', sortField: 'debt' }],
                    feeDetailTableRows,
                    undefined,
                    {
                      tab: 'fees',
                      disabled: feeReportLoading,
                      totalCount: report
                        ? feeDetailMode === 'debtors'
                          ? feeDetailTableRows.length
                          : Math.max(feeDetailTableRows.length, report.rowCount - report.summaryRows.length)
                        : undefined,
                    },
                    primaryLoading || feeReportError ? undefined : feeDetailMode === 'debtors' ? 'Должников нет' : 'Данных по гаражам нет',
                  )}
                </div>
              ) : null}
            </div>
          </div>
        </ReportWorkbookSheet>
      )
    }

    const [report, primaryLoading, refreshing] = getReportView(fundChangeReport, fundChangeReportLoading, fundChangeReportError)
    const fundRows = report?.rows.map((row) => [
      row.fundName,
      formatDateOnly(row.date),
      row.changeName,
      formatMoney(row.amount),
      formatMoney(row.balanceBefore),
      formatMoney(row.balanceAfter),
      row.actorDisplayName ?? '',
      row.reason,
    ]) ?? []
    return (
      <ReportWorkbookSheet title="Отчёт по изменению фондов">
        {renderPeriodFilter('funds', { from: 'С', to: 'По', extra: <ReportCheckboxMultiSelect label="Фонды" ariaLabel="Фонды отчета" allLabel="Все фонды" placeholder="Выберите фонды" resultsAriaLabel="Доступные фонды" selectedAriaLabel="Выбранные фонды" options={fundFilterOptions} loadOptions={loadFundFilterOptions} selectedValues={selectedFundIds} onChange={setSelectedFundIds} openOnFocus />, actions: renderReportExports('funds', (extension) => downloadDatedReport('funds', extension)) })}
        {renderReportLoadingState(primaryLoading, refreshing)}
        <label className="contractors-check-row">
          <input type="checkbox" aria-label="Только ручные операции из раздела «Фонды»" checked={manualFundChangesOnly} onChange={(event) => setManualFundChangesOnly(event.target.checked)} />
          {' '}Только ручные операции из раздела «Фонды»
        </label>
        {renderReportError(fundChangeReportError, fundChangeReportLoading)}
        {report ? (
          <div className="report-workbook-summary-row">
            <strong>Пополнено: {formatMoney(report.depositTotal)}</strong>
            <strong>Изъято: {formatMoney(report.withdrawalTotal)}</strong>
            <strong>Операций: {report.rowCount}</strong>
          </div>
        ) : null}
        {renderReportTable(
          'Отчет по изменению фондов',
          [{ label: 'Фонд', sortField: 'fundName' }, { label: 'Дата', sortField: 'date' }, { label: 'Изменение', sortField: 'changeName' }, { label: 'Изменение, руб.', sortField: 'amount' }, { label: 'Сумма до', sortField: 'balanceBefore' }, { label: 'Сумма после', sortField: 'balanceAfter' }, { label: 'Пользователь', sortField: 'actorDisplayName' }, { label: 'Комментарий', sortField: 'reason' }],
          fundRows,
          undefined,
          { tab: 'funds', disabled: fundChangeReportLoading, totalCount: report?.rowCount },
          primaryLoading || fundChangeReportError ? undefined : 'Операций за период нет',
        )}
      </ReportWorkbookSheet>
    )
  }

  return (
    <section className="dictionary-panel reports-panel reports-workbook-panel" aria-label="Отчеты">
      <div className="section-heading">
        <div>
          <p className="eyebrow">Отчеты</p>
          <h2>Отчетность ГСК</h2>
        </div>
      </div>

      <div className="report-tabs report-tabs--workbook" role="tablist" aria-label="Разделы отчетов">
        {reportWorkbookTabs.map((tab) => (
          <button
            type="button"
            role="tab"
            id={`report-tab-${tab.key}`}
            aria-label={tab.label}
            aria-selected={activeReportTab === tab.key}
            aria-controls={`report-panel-${tab.key}`}
            data-report-tab={tab.key}
            title={tab.label}
            tabIndex={activeReportTab === tab.key ? 0 : -1}
            className={activeReportTab === tab.key ? 'is-active' : undefined}
            onKeyDown={(event) => {
              const tabs = Array.from(event.currentTarget.parentElement?.querySelectorAll<HTMLButtonElement>('[role="tab"]') ?? [])
              const target = event.key === 'Home' ? tabs[0]
                : event.key === 'End' ? tabs.at(-1)
                  : event.key === 'ArrowRight' ? tabs[tabs.indexOf(event.currentTarget) + 1] ?? tabs[0]
                    : event.key === 'ArrowLeft' ? tabs[tabs.indexOf(event.currentTarget) - 1] ?? tabs.at(-1)
                      : null
              if (target) {
                event.preventDefault()
                target.focus()
              }
            }}
            onClick={() => {
              setActiveReportTab(tab.key)
            }}
            key={tab.key}
          >
            <span>
              {tab.compactLabel ? <>{tab.compactLabel[0]}<br />{tab.compactLabel[1]}</> : tab.label}
            </span>
          </button>
        ))}
      </div>

      <div className="report-tab-panel" role="tabpanel" id={`report-panel-${activeReportTab}`} aria-labelledby={`report-tab-${activeReportTab}`}>
        {renderActiveReport()}
      </div>

      <ToastViewport toast={toast} onDismiss={dismissToast} />

      {garageQuickListEditor ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => {
          if (!garageQuickListSaving) setGarageQuickListEditor(null)
        }}>
          <section ref={garageQuickListDialogRef} className="detail-dialog dictionary-confirmation-dialog report-garage-quick-list-dialog" role="dialog" aria-modal="true" aria-labelledby="garage-quick-list-editor-title" aria-describedby="garage-quick-list-editor-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Отчёт по гаражам</p>
                <h3 id="garage-quick-list-editor-title">{garageQuickListEditor.id ? 'Изменить быстрый список' : 'Создать быстрый список'}</h3>
              </div>
              <button className="icon-button" type="button" aria-label="Закрыть форму быстрого списка" disabled={garageQuickListSaving} onClick={() => setGarageQuickListEditor(null)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p id="garage-quick-list-editor-description">Выбрано гаражей: {garageQuickListEditor.garageIds.length}. Доступен всем с правом отчётов.</p>
            <form noValidate onSubmit={(event) => {
              event.preventDefault()
              void saveGarageQuickList()
            }}>
              <FormField label="Название списка">
                <input
                  ref={garageQuickListNameRef}
                  aria-label="Название быстрого списка"
                  value={garageQuickListEditor.name}
                  maxLength={100}
                  required
                  disabled={garageQuickListSaving}
                  onChange={(event) => {
                    setGarageQuickListEditor({ ...garageQuickListEditor, name: event.target.value })
                    setGarageQuickListError(null)
                  }}
                />
              </FormField>
              <fieldset disabled={garageQuickListSaving} className="report-quick-list-garages">
                <ReportCheckboxMultiSelect
                  label="Гаражи списка"
                  ariaLabel="Гаражи списка"
                  allLabel="Гаражи не выбраны"
                  placeholder="Номер гаража или ФИО владельца"
                  resultsAriaLabel="Найденные гаражи списка"
                  selectedAriaLabel="Выбранные гаражи списка"
                  options={garageFilterOptions}
                  loadOptions={loadGarageFilterOptions}
                  selectedValues={garageQuickListEditor.garageIds}
                  required
                  openOnFocus
                  onChange={(garageIds) => {
                    setGarageQuickListEditor({ ...garageQuickListEditor, garageIds })
                    setGarageQuickListError(null)
                  }}
                />
              </fieldset>
              {garageQuickListError ? <FormError>{garageQuickListError}</FormError> : null}
              {garageQuickListError && garageQuickListEditor.id ? <button className="ghost-button" type="button" disabled={garageQuickListSaving} onClick={() => void reloadGarageQuickList()}>Отбросить черновик и загрузить актуальный список</button> : null}
              <div className="detail-dialog-actions">
                <button className="ghost-button" type="button" disabled={garageQuickListSaving} onClick={() => setGarageQuickListEditor(null)}>Отмена</button>
                <button className="primary-button" type="submit" disabled={garageQuickListSaving}>
                  {garageQuickListSaving ? <LoaderCircle className="button-spinner" size={16} aria-hidden="true" /> : null}
                  {garageQuickListSaving ? 'Сохраняем...' : garageQuickListEditor.id ? 'Сохранить список' : 'Создать список'}
                </button>
              </div>
            </form>
          </section>
        </div>
      ) : null}

      {garageQuickListDeleteTarget ? (
        <div className="modal-backdrop" role="presentation" onMouseDown={() => {
          if (!garageQuickListSaving) setGarageQuickListDeleteTarget(null)
        }}>
          <section ref={garageQuickListDeleteDialogRef} className="detail-dialog dictionary-confirmation-dialog report-garage-quick-list-dialog" role="alertdialog" aria-modal="true" aria-labelledby="garage-quick-list-delete-title" aria-describedby="garage-quick-list-delete-description" onMouseDown={(event) => event.stopPropagation()}>
            <div className="detail-dialog-header">
              <div>
                <p className="eyebrow">Удаление списка</p>
                <h3 id="garage-quick-list-delete-title">Удалить список «{garageQuickListDeleteTarget.name}»?</h3>
              </div>
              <button className="icon-button" type="button" aria-label="Закрыть подтверждение удаления списка" disabled={garageQuickListSaving} onClick={() => setGarageQuickListDeleteTarget(null)}>
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <p id="garage-quick-list-delete-description">Удалится только быстрый список. Гаражи, операции и отчёты не изменятся; действие сохранится в истории.</p>
            <label>
              <span>Причина удаления</span>
              <textarea
                aria-label="Причина удаления быстрого списка"
                value={garageQuickListDeleteReason}
                maxLength={1000}
                required={actionCommentsRequired}
                disabled={garageQuickListSaving}
                onChange={(event) => {
                  setGarageQuickListDeleteReason(event.target.value)
                  setGarageQuickListError(null)
                }}
              />
            </label>
            {garageQuickListError ? <FormError>{garageQuickListError}</FormError> : null}
            {garageQuickListError ? <button className="ghost-button" type="button" disabled={garageQuickListSaving} onClick={() => void reloadGarageQuickList()}>Загрузить актуальный список</button> : null}
            <div className="detail-dialog-actions">
              <button ref={garageQuickListDeleteCancelRef} className="ghost-button" type="button" disabled={garageQuickListSaving} onClick={() => setGarageQuickListDeleteTarget(null)}>Отмена</button>
              <button className="ghost-button danger-button" type="button" disabled={garageQuickListSaving} onClick={() => void deleteGarageQuickList()}>
                {garageQuickListSaving ? <LoaderCircle className="button-spinner" size={16} aria-hidden="true" /> : <Trash2 size={16} aria-hidden="true" />}
                {garageQuickListSaving ? 'Удаляем...' : 'Удалить список'}
              </button>
            </div>
          </section>
        </div>
      ) : null}
    </section>
  )
}

function ReportWorkbookSheet({ children, title }: { children: ReactNode; title: string }) {
  return (
    <div className="report-workbook-sheet">
      <h3>{title}</h3>
      {children}
    </div>
  )
}
