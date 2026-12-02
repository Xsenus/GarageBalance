import { authenticatedJsonApiFetch } from './authenticatedApiFetch'
import type { UpsertGarageMeterStartValueRequest } from './dictionariesApi'

export type MeterStartValueRequest = { garageId: string; meterKind: string; value: number | null; reason?: string }
export type MeterConnectionChangeDto = { meterKind: string; label: string; oldValue: number | null; newValue: number | null; oldConnectedOn: string | null; newConnectedOn: string | null }
export type MeterConnectionPreviewDto = {
  garageId: string
  garageNumber: string
  changes: MeterConnectionChangeDto[]
  accrualChanges: Array<{ accrualId: string; accountingMonth: string; meterKind: string | null; oldAmount: number; newAmount: number; oldRequiresMeterReading: boolean; newRequiresMeterReading: boolean }>
}
export type MeterConnectionBatchRequest = { meterKind: string; connectedOn: string; items: Array<{ garageId: string; value: number | null }>; reason?: string }

export type PaymentAllocationDto = {
  allocationKind: 'starting_balance' | 'month' | 'overpayment'
  accountingMonth: string | null
  label: string
  debtBefore: number
  paidAmount: number
  debtAfter: number
}

export type FinancialOperationDto = {
  id: string
  operationKind: 'income' | 'expense'
  operationDate: string
  accountingMonth: string
  amount: number
  receiptBatchId?: string | null
  expensePaymentType?: ExpensePaymentType | null
  expensePaymentSource?: ExpensePaymentSource | null
  documentNumber: string | null
  comment: string | null
  garageId: string | null
  garageNumber: string | null
  ownerName: string | null
  incomeTypeId: string | null
  incomeTypeName: string | null
  supplierId: string | null
  supplierName: string | null
  expenseTypeId: string | null
  expenseTypeName: string | null
  expenseFundId?: string | null
  expenseFundName?: string | null
  counterpartyName?: string | null
  negativeFundBalanceConfirmed?: boolean
  feeCampaignId?: string | null
  irregularPaymentId?: string | null
  targetAccrualId?: string | null
  garageDebtBefore: number | null
  garageDebtAfter: number | null
  garageServiceAccrualTotal?: number | null
  garageServiceDebtAfter?: number | null
  supplierDebtBefore: number | null
  supplierDebtAfter: number | null
  paymentAllocations: PaymentAllocationDto[]
  isCanceled: boolean
  staffMemberId: string | null
  staffMemberName: string | null
  staffDepartmentName: string | null
  createdAtUtc: string
  version?: string
}

export type FinanceSummaryDto = {
  incomeTotal: number
  expenseTotal: number
  accrualTotal: number
  balance: number
  debt: number
  operationCount: number
  accrualCount: number
  meterReadingCount: number
  incomeCount?: number
  expenseCount?: number
  supplierAccrualCount?: number
}

export type ExpensePaymentType = 'with_receipt' | 'without_receipt'
export type ExpensePaymentSource = 'bank' | 'cash'

export class FinanceApiError extends Error {
  readonly code: string
  readonly status: number

  constructor(
    code: string,
    message: string,
    status: number,
  ) {
    super(message)
    this.name = 'FinanceApiError'
    this.code = code
    this.status = status
  }
}

export type FinancePagedResult<TItem> = {
  items: TItem[]
  totalCount: number
  offset: number
  limit: number
}

export type FinancePageParams = {
  accrualId?: string
  incomeTypeId?: string
  irregularPaymentId?: string
  feeCampaignId?: string
  monthFrom?: string
  monthTo?: string
  search?: string
  garageId?: string
  supplierId?: string
  staffMemberId?: string
  offset?: number
  limit?: number
  includeCanceled?: boolean
}

export type FinancialJournalEntryDto = {
  id: string
  entityType: 'financial_operation' | 'accrual' | 'supplier_accrual' | 'staff_salary_adjustment' | 'fund_operation' | 'cash_bank_transfer' | 'cash_bank_balance_operation'
  operationType: string
  operationDate: string
  accountingMonth: string | null
  amount: number
  counterparty: string
  category: string
  documentNumber: string | null
  comment: string | null
  source: string
  isCanceled: boolean
  createdAtUtc: string
  version: string | null
  canEdit: boolean
  canCancel: boolean
  canRestore: boolean
  protectionReason: string | null
  correctionHint: string | null
}

export type FinancialJournalPageParams = {
  dateFrom?: string
  dateTo?: string
  entityType?: string
  counterparty?: string
  status?: 'active' | 'canceled' | ''
  document?: string
  offset?: number
  limit?: number
}

export type RegularAccrualRecalculationRowDto = {
  accrualId: string
  garageNumber: string
  currentAmount: number
  proposedAmount: number | null
  difference: number | null
  action: 'update' | 'cancel' | 'snapshot' | 'unchanged' | 'paid' | 'error'
  explanation: string
  isPaid: boolean
}

export type RegularAccrualRecalculationPreviewDto = {
  accountingMonth: string
  incomeTypeId: string
  incomeTypeName: string
  tariffId: string
  tariffName: string
  totalCount: number
  changeCount: number
  snapshotOnlyCount: number
  unchangedCount: number
  protectedPaidCount: number
  errorCount: number
  currentTotal: number
  proposedTotal: number
  previewFingerprint: string
  applied: boolean
  rows: RegularAccrualRecalculationRowDto[]
}

export type AccrualDto = {
  id: string
  garageId: string
  garageNumber: string
  ownerName: string | null
  incomeTypeId: string
  incomeTypeName: string
  accountingMonth: string
  accountingYear: number | null
  amount: number
  source: 'manual' | 'regular' | 'debt_transfer' | 'fee_campaign'
  comment: string | null
  isCanceled: boolean
  dueDate: string
  overdueFromDate: string
  irregularPaymentId: string | null
  irregularPaymentName: string | null
  basis: string | null
  feeCampaignId: string | null
  feeCampaignName: string | null
}

export type AccrualDueDateReviewDto = {
  accrualId: string
  garageNumber: string
  incomeTypeName: string
  accountingMonth: string
  amount: number
  source: string
  temporaryDueDate: string
  temporaryOverdueFromDate: string
  reasonCode: string
}

export type SupplierAccrualDto = {
  id: string
  supplierId: string
  supplierName: string
  expenseTypeId: string
  expenseTypeName: string
  accountingMonth: string
  amount: number
  source: 'manual' | 'regular'
  documentNumber: string | null
  comment: string | null
  isCanceled: boolean
  expenseFundId?: string | null
  expenseFundName?: string | null
}

export type MeterReadingDto = {
  id: string
  garageId: string
  garageNumber: string
  ownerName: string | null
  meterKind: string
  accountingMonth: string
  readingDate: string
  currentValue: number
  previousValue: number
  consumption: number
  hasGapWarning: boolean
  comment: string | null
  isCanceled: boolean
  version: string
  meterDeviceId?: string | null
  meterDeviceSerialNumber?: string | null
  previousDeviceConsumption?: number
  isMeterReplacement?: boolean
}

export type ReplaceMeterDeviceRequest = {
  garageId: string
  meterKind: string
  accountingMonth: string
  replacementDate: string
  newSerialNumber: string
  newInitialValue: number
  currentValue?: number
  removedDeviceFinalValue: number
  reason: string
  meterReadingId?: string
  expectedReadingVersion?: string
}

export type MeterDeviceDto = {
  accountingOpeningDate?: string | null
  id: string
  garageId: string
  meterKind: string
  serialNumber: string
  installedOn: string
  removedOn: string | null
  initialValue: number
  finalValue: number | null
  version: string
  lastReadingValue?: number | null
    replacedDeviceId?: string | null
    replacementAccountingMonth?: string | null
    replacementReadingId?: string | null
    replacementReadingVersion?: string | null
    replacementReason?: string | null
    isCanceled?: boolean
    cancellationReason?: string | null
    canceledAtUtc?: string | null
    requiresRestoredValue?: boolean
    serviceName?: string | null
}

export type MeterDeviceReplacementDto = { device: MeterDeviceDto; reading: MeterReadingDto }
export type MeterDeviceReplacementCancellationDto = { restoredDevice: MeterDeviceDto; reading: MeterReadingDto }

export type CancelMeterDeviceReplacementRequest = {
  expectedDeviceVersion: string
  expectedReadingVersion: string
  accountingMonth: string
  reason: string
  restoredCurrentValue?: number
}

export type MeterReadingYearGarageDto = {
  startValue?: number | null
  startValueDate?: string | null
  startValueSource?: 'connection' | 'device' | 'legacy' | 'unknown' | null
  startValueDeviceSerial?: string | null
  accountingStartMonth?: string | null
  id: string
  number: string
  initialReadingMonth?: string | null
  initialReadingValue?: number | null
  connectedOn?: string | null
  closedOn?: string | null
  requiresStartValue?: boolean
  requiresConnectionDate?: boolean
}

export type MeterReadingYearValueDto = {
  meterReplacement?: MeterReplacementMarkerDto | null
  id: string
  garageId: string
  accountingMonth: string
  readingDate?: string
  currentValue: number
  version: string
  meterDeviceId?: string | null
  meterDeviceSerialNumber?: string | null
  isMeterReplacement?: boolean
}

export type SupplierOpeningBalanceDto = {
  supplierId: string
  monthFrom: string
  startingBalance: number
  priorAccrualTotal: number
  priorPaymentTotal: number
  openingBalance: number
}

export type FinancialReportPeriodDto = {
  monthFrom: string
  monthTo: string
  defaultMonthFrom?: string | null
  defaultMonthTo?: string | null
}

export type GarageFullPaymentQuoteLineDto = {
  incomeTypeId: string | null
  incomeTypeName: string
  accountingMonth: string
  outstandingAmount: number
  isOpeningDebt: boolean
  feeCampaignId?: string | null
  irregularPaymentId?: string | null
}

export type GarageFullPaymentQuoteDto = {
  garageId: string
  garageNumber: string
  ownerName: string | null
  totalAmount: number
  lines: GarageFullPaymentQuoteLineDto[]
  accountingMonthThrough?: string
}

export type MeterReadingYearPageDto = {
  garages: MeterReadingYearGarageDto[]
  readings: MeterReadingYearValueDto[]
  totalCount: number
  offset: number
  limit: number
  currentAccountingMonth?: string
}

export type MissingMeterReadingDto = {
  garageId: string
  garageNumber: string
  ownerName: string | null
  meterKind: string
  accountingMonth: string
}

export type GarageBalanceHistoryRowDto = {
  accountingMonth: string
  openingDebt: number
  accrualAmount: number
  incomeAmount: number
  closingDebt: number
}

export type GarageBalanceHistoryDto = {
  garageId: string
  garageNumber: string
  ownerName: string | null
  monthFrom: string
  monthTo: string
  startingBalance: number
  accrualTotal: number
  incomeTotal: number
  debt: number
  rows: GarageBalanceHistoryRowDto[]
}

export type GarageOverdueDebtRowDto = {
  accrualId?: string | null
  chargeName?: string | null
  rowKind: 'opening_balance' | 'accrual'
  incomeTypeId: string | null
  incomeTypeName: string
  accountingMonth: string | null
  dueDate: string | null
  overdueFromDate: string | null
  originalAmount: number
  paidAmount: number
  outstandingAmount: number
}

export type GarageOverdueDebtDto = {
  garageId: string
  garageNumber: string
  ownerName: string | null
  asOfDate: string
  total: number
  balance?: number
  rows: GarageOverdueDebtRowDto[]
}

export type MeterDeviceReplacementDetailsDto = { device: MeterDeviceDto; removedDevice: MeterDeviceDto; reading: MeterReadingDto | null }
export type UpdateMeterDeviceReplacementRequest = {
  expectedDeviceVersion: string
  expectedRemovedDeviceVersion: string
  expectedReadingVersion: string
  accountingMonth: string
  replacementDate: string
  newSerialNumber: string
  removedDeviceFinalValue: number
  newInitialValue: number
  reason: string
}

export type MeterReplacementMarkerDto = {
  deviceId: string
  date: string
  oldSerial: string
  oldFinalValue: number | null
  newSerial: string
  newInitialValue: number
  currentValue: number
  removedDevicesConsumption: number
  totalConsumption: number
  isAccountingRestart?: boolean
}

export type GarageIncomeWorksheetRowDto = {
  meterReplacement?: MeterReplacementMarkerDto | null
  discountAmount?: number
  calculationIssue?: string | null
  accountingMonth: string
  incomeTypeId: string | null
  incomeTypeName: string
  annualAccrualId?: string | null
  meterKind: string | null
  meterReadingId?: string | null
  meterReadingVersion?: string | null
  meterReadingDate?: string | null
  meterValue: number | null
  meterConsumption: number | null
  accrualAmount: number
  payableAmount?: number
  incomeAmount: number
  advanceAmount?: number
  debt: number
  feeCampaignId?: string | null
  feeCampaignRemainingAmount?: number | null
  irregularPaymentId?: string | null
  irregularPaymentRemainingAmount?: number | null
  calculationDetails?: AccrualCalculationDetailsDto | null
  reason?: string | null
  incomeTypeCode?: string | null
}

export type AccrualCalculationTierDto = {
  from: number
  to: number | null
  quantity: number
  rate: number
  amount: number
}

export type AccrualCalculationLineDto = {
  peopleCount?: number | null
  effectiveFrom: string
  effectiveTo: string
  days: number
  monthDays: number
  calculationBase: string | null
  calculationMode: 'fixed' | 'people' | 'metered' | 'metered_tiered' | 'no_tariff' | string
  unitName: string
  rate: number
  quantity: number
  amount: number
  tiers: AccrualCalculationTierDto[]
  formula: string
  hasTariff: boolean
}

export type AccrualCalculationDetailsDto = {
  version: number
  accountingMonth: string
  previousMeterValue: number | null
  currentMeterValue: number | null
  meterConsumption: number | null
  requiresMeter: boolean
  volumeAllocationRule: string | null
  lines: AccrualCalculationLineDto[]
  totalAmount: number
  averageRate?: number | null
  rateAveragingRule?: string | null
  monthlyCalculationFormula?: string | null
}

export type GarageIncomeWorksheetDto = {
  heldAnnualYears?: number[]
  garageId: string
  garageNumber: string
  ownerName: string | null
  monthFrom: string
  monthTo: string
  openingBalance: number
  openingDebt: number
  unrepresentedOpeningDebt?: number
  accrualTotal: number
  incomeTotal: number
  advanceTotal?: number
  debtTotal: number
  closingBalance: number
  closingDebt: number
  rows: GarageIncomeWorksheetRowDto[]
}

export type ExpenseWorksheetRowDto = {
  rowKind: 'supplier' | 'staff' | string
  supplierId: string | null
  staffMemberId: string | null
  counterpartyName: string | null
  expenseTypeId: string | null
  expenseTypeName: string
  expenseFundId?: string | null
  expenseFundName?: string | null
  openingBalance: number
  openingDebt?: number
  openingAdvance?: number
  closingDebt?: number
  closingAdvance?: number
  accrualAmount: number
  baseAccrualAmount?: number
  bonusAmount?: number
  penaltyAmount?: number
  expenseAmount: number
  balance: number
  collectedAmount: number | null
  difference: number | null
  operationId?: string | null
  operationDate?: string | null
  accountingMonth?: string | null
  expensePaymentType?: ExpensePaymentType | null
  expensePaymentSource?: ExpensePaymentSource | null
  documentNumber?: string | null
  comment?: string | null
  operationVersion?: string | null
}

export type ExpenseWorksheetDto = {
  accountingMonth: string
  monthFrom?: string
  monthTo?: string
  openingBalanceTotal: number
  openingDebtTotal?: number
  openingAdvanceTotal?: number
  closingDebtTotal?: number
  closingAdvanceTotal?: number
  accrualTotal: number
  expenseTotal: number
  balanceTotal: number
  collectedTotal: number
  differenceTotal: number
  bankAmount: number
  cashAmount: number
  rows: ExpenseWorksheetRowDto[]
}

export type ExpenseWorksheetSupplierBreakdownEntryDto = {
  id: string
  entryKind: 'accrual' | 'payment' | string
  accountingMonth: string
  operationDate: string | null
  amount: number
  documentNumber: string | null
  comment: string | null
  source: string | null
  isCanceled?: boolean
  version?: string | null
  cancellationReason?: string | null
  expensePaymentType?: ExpensePaymentType | null
  expensePaymentSource?: ExpensePaymentSource | null
  expenseFundId?: string | null
  counterpartyName?: string | null
}

export type ExpenseWorksheetSupplierBreakdownDto = {
  supplierId: string
  expenseTypeId: string
  monthFrom: string
  monthTo: string
  accrualTotal: number
  expenseTotal: number
  items: ExpenseWorksheetSupplierBreakdownEntryDto[]
  totalCount: number
  offset: number
  limit: number
}

export type ExpenseWorksheetStaffBreakdownDto = {
  staffMemberId: string
  expenseTypeId: string | null
  monthFrom: string
  monthTo: string
  baseAccrualTotal: number
  bonusTotal: number
  penaltyTotal: number
  accrualTotal: number
  expenseTotal: number
  items: ExpenseWorksheetSupplierBreakdownEntryDto[]
  totalCount: number
  offset: number
  limit: number
}

export type CreateIncomeOperationRequest = {
  garageId: string
  incomeTypeId: string
  operationDate: string
  accountingMonth: string
  amount: number
  receiptBatchId?: string
  documentNumber?: string
  comment?: string
  feeCampaignId?: string
  irregularPaymentId?: string
  targetAccrualId?: string
  expectedVersion?: string
}

export type GarageAnnualPaymentItemDto = {
  accrualId: string | null
  incomeTypeId: string
  serviceName: string
  accountingYear: number
  accountingMonth: string
  dueDate: string
  overdueFromDate: string
  amount: number | null
  paidAmount: number
  outstandingAmount: number
  status: 'scheduled' | 'unpaid' | 'partial' | 'paid'
  destinationFundId: string | null
  destinationFundName: string | null
  canRecordPayment: boolean
  tariffName?: string | null
}

export type GarageAnnualPaymentPreviewDto = {
  generationHeld?: boolean
  accountingYear: number
  items: Array<{
    incomeTypeId: string
    serviceName: string
    tariffName: string
    accountingMonth: string
    fullAmount: number
    destinationFundId: string | null
    destinationFundName: string | null
  }>
}

export type GarageAnnualPaymentsDto = {
  generationHeld?: boolean
  garageId: string
  garageNumber: string
  ownerName: string | null
  accountingYear: number
  accruedTotal: number
  paidTotal: number
  outstandingTotal: number
  items: GarageAnnualPaymentItemDto[]
}

export type CreateFullGaragePaymentLineRequest = {
  incomeTypeId?: string
  accountingMonth: string
  amount: number
  comment?: string
  isOpeningDebt?: boolean
  feeCampaignId?: string
  irregularPaymentId?: string
}

export type CreateFullGaragePaymentRequest = {
  garageId: string
  operationDate: string
  lines: CreateFullGaragePaymentLineRequest[]
  receiptBatchId?: string
}

export type FullGaragePaymentDto = {
  receiptBatchId: string
  totalAmount: number
  operations: FinancialOperationDto[]
}

export type IncomePaymentWarningRequest = {
  garageId: string
  incomeTypeId: string
  operationDate: string
  excludedOperationId?: string
}

export type IncomePaymentWarningDto = {
  isElectricityPayment: boolean
  previousPaymentDate: string | null
  daysSincePreviousPayment: number | null
  requiresConfirmation: boolean
}

export type CreateExpenseOperationRequest = {
  supplierId?: string | null
  expenseTypeId: string
  expensePaymentType: ExpensePaymentType
  expensePaymentSource: ExpensePaymentSource
  expenseFundId?: string
  counterpartyName?: string
  confirmNegativeFundBalance?: boolean
  operationDate: string
  accountingMonth: string
  amount: number
  documentNumber?: string
  comment?: string
  expectedVersion?: string
}

export type CreateStaffPaymentRequest = {
  expensePaymentSource?: ExpensePaymentSource
  staffMemberId: string
  operationDate: string
  accountingMonth: string
  amount: number
  documentNumber?: string
  comment?: string
}

export type UpdateStaffPaymentRequest = CreateStaffPaymentRequest & {
  expectedVersion: string
}

export type CancelFinanceEntryRequest = {
  reason: string
  expectedVersion?: string
  allowNegativeFundBalance?: boolean
}

export type CreateAccrualRequest = {
  garageId: string
  incomeTypeId: string
  accountingMonth: string
  amount: number
  source: 'manual' | 'regular'
  comment?: string
  irregularPaymentId?: string | null
  basis?: string | null
}

export type CreateDebtTransferRequest = {
  garageId: string
  sourceMonth: string
  targetMonth: string
  amount: number
  comment?: string
}

export type CreateSupplierAccrualRequest = {
  supplierId: string
  expenseTypeId: string
  accountingMonth: string
  amount: number
  source: 'manual' | 'regular'
  documentNumber?: string
  comment?: string
}

export type GenerateRegularAccrualsRequest = {
  incomeTypeId: string
  tariffId: string
  accountingMonth: string
  comment?: string
}

export type GenerateRegularCatalogAccrualsRequest = {
  accountingMonth: string
  comment?: string
}

export type GenerateSupplierGroupSalaryAccrualsRequest = {
  supplierGroupId: string
  accountingMonth: string
  amount: number
  documentNumber?: string
  comment?: string
}

export type GenerateFeeCampaignAccrualsRequest = {
  feeCampaignId: string
  accountingMonth: string
  comment?: string
}

export type RegularAccrualGenerationResultDto = {
  accountingMonth: string
  incomeTypeId: string
  incomeTypeName: string
  tariffId: string
  tariffName: string
  calculationBase: string
  createdCount: number
  skippedCount: number
  totalAmount: number
  createdAccruals: AccrualDto[]
  skippedGarages: string[]
}

export type RegularCatalogAccrualGenerationResultDto = {
  accountingMonth: string
  serviceCount: number
  createdCount: number
  skippedCount: number
  totalAmount: number
  serviceResults: RegularAccrualGenerationResultDto[]
  skippedServices: string[]
}

export type SupplierGroupSalaryAccrualGenerationResultDto = {
  accountingMonth: string
  supplierGroupId: string
  supplierGroupName: string
  expenseTypeId: string
  expenseTypeName: string
  createdCount: number
  skippedCount: number
  totalAmount: number
  createdAccruals: SupplierAccrualDto[]
  skippedSuppliers: string[]
}

export type FeeCampaignAccrualGenerationResultDto = {
  accountingMonth: string
  feeCampaignId: string
  feeCampaignName: string
  incomeTypeId: string
  incomeTypeName: string
  contributionAmount: number
  createdCount: number
  skippedCount: number
  totalAmount: number
  createdAccruals: AccrualDto[]
  skippedGarages: string[]
}

export type CreateMeterReadingRequest = {
  garageId: string
  meterKind: string
  accountingMonth: string
  readingDate: string
  currentValue: number
  comment?: string
  expectedVersion?: string
  periodOverrideReason?: string
}

export type CreateIrregularAccrualRequest = {
  garageId: string
  irregularPaymentId?: string
  basis: string
  amount: number
  accountingMonth: string
  comment?: string
}

export type StaffSalaryAdjustmentType = 'bonus' | 'penalty'

export type CreateStaffSalaryAdjustmentRequest = {
  staffMemberId: string
  accountingMonth: string
  adjustmentType: StaffSalaryAdjustmentType
  amount: number
  documentNumber?: string
  reason: string
}

export type StaffSalaryAdjustmentDto = {
  id: string
  staffMemberId: string
  staffMemberName: string
  accountingMonth: string
  adjustmentType: StaffSalaryAdjustmentType
  amount: number
  documentNumber: string | null
  reason: string
  isCanceled?: boolean
  cancellationReason?: string | null
  version?: string
}

export type UpdateStaffSalaryAdjustmentRequest = CreateStaffSalaryAdjustmentRequest & {
  expectedVersion: string
}

export type CreateCashBankTransferRequest = {
  transferDate: string
  amount: number
  comment?: string
}

export type CashBankTransferDto = {
  id: string
  transferDate: string
  amount: number
  comment: string | null
  createdAtUtc: string
}

export type SavePaymentFormMeterReadingRequest = CreateMeterReadingRequest & {
  meterReadingId?: string
}

export type CorrectHistoricalMeterReadingRequest = {
  readingDate: string
  currentValue: number
  comment?: string
  reason?: string
  expectedVersion: string
}

export type FinanceClient = {
  connectMeterServicesBatch?(accessToken: string, request: MeterConnectionBatchRequest): Promise<{ items: Array<{ garageId: string; garageNumber: string; changes: MeterConnectionChangeDto[] }> }>
  setMeterStartValue?(accessToken: string, request: MeterStartValueRequest): Promise<{ garageId: string; garageNumber: string; changes: MeterConnectionChangeDto[] }>
  previewMeterConnections?(accessToken: string, request: { garageId: string; garageVersion: string; values: UpsertGarageMeterStartValueRequest[] }, signal?: AbortSignal): Promise<MeterConnectionPreviewDto>
  getFinancialJournalPage?(accessToken: string, params?: FinancialJournalPageParams, signal?: AbortSignal): Promise<FinancePagedResult<FinancialJournalEntryDto>>
  getOperations(accessToken: string, limit?: number, signal?: AbortSignal): Promise<FinancialOperationDto[]>
  getOperationsPage(accessToken: string, params?: FinancePageParams & { operationKind?: 'income' | 'expense' }, signal?: AbortSignal): Promise<FinancePagedResult<FinancialOperationDto>>
  getAccruals(accessToken: string, limit?: number, signal?: AbortSignal): Promise<AccrualDto[]>
  getAccrualsPage(accessToken: string, params?: FinancePageParams, signal?: AbortSignal): Promise<FinancePagedResult<AccrualDto>>
  getAccrualDueDateReviewPage?(accessToken: string, params?: Pick<FinancePageParams, 'offset' | 'limit'>): Promise<FinancePagedResult<AccrualDueDateReviewDto>>
  getSupplierAccruals(accessToken: string, limit?: number, signal?: AbortSignal): Promise<SupplierAccrualDto[]>
  getSupplierAccrualsPage(accessToken: string, params?: FinancePageParams, signal?: AbortSignal): Promise<FinancePagedResult<SupplierAccrualDto>>
  getSupplierOpeningBalance(accessToken: string, supplierId: string, monthFrom: string, signal?: AbortSignal): Promise<SupplierOpeningBalanceDto>
  getFinancialReportPeriod(accessToken: string, params: { garageId?: string; supplierId?: string; staffMemberId?: string }, signal?: AbortSignal): Promise<FinancialReportPeriodDto>
  getMeterReadings(accessToken: string, limit?: number, signal?: AbortSignal): Promise<MeterReadingDto[]>
  getMeterReadingsPage(accessToken: string, params?: FinancePageParams & { meterKind?: string }, signal?: AbortSignal): Promise<FinancePagedResult<MeterReadingDto>>
  getMeterReadingYearPage(accessToken: string, params: { year: number; meterKind: string; offset?: number; limit?: number }, signal?: AbortSignal): Promise<MeterReadingYearPageDto>
  getMissingMeterReadings(accessToken: string, params?: { accountingMonth?: string; meterKind?: string; search?: string; limit?: number }, signal?: AbortSignal): Promise<MissingMeterReadingDto[]>
  getGarageBalanceHistory(accessToken: string, garageId: string, params?: { monthFrom?: string; monthTo?: string }, signal?: AbortSignal): Promise<GarageBalanceHistoryDto>
  getGarageOverdueDebt(accessToken: string, garageId: string, signal?: AbortSignal): Promise<GarageOverdueDebtDto>
  getGarageFullPaymentQuote(accessToken: string, garageId: string, signal?: AbortSignal): Promise<GarageFullPaymentQuoteDto>
  getGarageIncomeWorksheet(accessToken: string, garageId: string, params?: { monthFrom?: string; monthTo?: string; refreshOnly?: boolean }, signal?: AbortSignal): Promise<GarageIncomeWorksheetDto>
  calculateGarageIncomeWorksheet?(accessToken: string, garageId: string, request: { monthFrom?: string; monthTo?: string }, signal?: AbortSignal): Promise<GarageIncomeWorksheetDto>
  getGarageAnnualPayments(accessToken: string, garageId: string, year: number, signal?: AbortSignal): Promise<GarageAnnualPaymentsDto>
  calculateGarageAnnualPayments(accessToken: string, garageId: string, year: number, signal?: AbortSignal): Promise<GarageAnnualPaymentsDto>
  previewGarageAnnualPayments(accessToken: string, request: { peopleCount: number; floorCount: number; initialWaterMeterValue?: number | null; initialElectricityMeterValue?: number | null }, signal?: AbortSignal): Promise<GarageAnnualPaymentPreviewDto>
  getExpenseWorksheet(accessToken: string, params?: { accountingMonth?: string; monthFrom?: string; monthTo?: string }, signal?: AbortSignal): Promise<ExpenseWorksheetDto>
  getExpenseWorksheetSupplierBreakdown(accessToken: string, params: { supplierId: string; expenseTypeId: string; monthFrom: string; monthTo: string; offset?: number; limit?: number }, signal?: AbortSignal): Promise<ExpenseWorksheetSupplierBreakdownDto>
  getExpenseWorksheetStaffBreakdown(accessToken: string, params: { staffMemberId: string; expenseTypeId?: string; monthFrom: string; monthTo: string; offset?: number; limit?: number }, signal?: AbortSignal): Promise<ExpenseWorksheetStaffBreakdownDto>
  getSummary(accessToken: string, params?: FinancePageParams, signal?: AbortSignal): Promise<FinanceSummaryDto>
  getIncomePaymentWarning(accessToken: string, request: IncomePaymentWarningRequest, signal?: AbortSignal): Promise<IncomePaymentWarningDto>
  createIncome(accessToken: string, request: CreateIncomeOperationRequest): Promise<FinancialOperationDto>
  createFullGaragePayment(accessToken: string, request: CreateFullGaragePaymentRequest): Promise<FullGaragePaymentDto>
  updateIncome(accessToken: string, operationId: string, request: CreateIncomeOperationRequest): Promise<FinancialOperationDto>
  createExpense(accessToken: string, request: CreateExpenseOperationRequest): Promise<FinancialOperationDto>
  updateStaffSalaryAccrual(accessToken: string, staffMemberId: string, request: { accountingMonth: string; amount: number; expectedAmount: number; reason?: string }): Promise<number>
  createStaffPayment(accessToken: string, request: CreateStaffPaymentRequest): Promise<FinancialOperationDto>
  updateStaffPayment(accessToken: string, operationId: string, request: UpdateStaffPaymentRequest): Promise<FinancialOperationDto>
  createStaffSalaryAdjustment(accessToken: string, request: CreateStaffSalaryAdjustmentRequest): Promise<StaffSalaryAdjustmentDto>
  updateStaffSalaryAdjustment(accessToken: string, adjustmentId: string, request: UpdateStaffSalaryAdjustmentRequest): Promise<StaffSalaryAdjustmentDto>
  cancelStaffSalaryAdjustment(accessToken: string, adjustmentId: string, request: { reason: string; expectedVersion: string }): Promise<StaffSalaryAdjustmentDto>
  restoreStaffSalaryAdjustment(accessToken: string, adjustmentId: string, expectedVersion: string): Promise<StaffSalaryAdjustmentDto>
  createCashBankTransfer(accessToken: string, request: CreateCashBankTransferRequest): Promise<CashBankTransferDto>
  updateExpense(accessToken: string, operationId: string, request: CreateExpenseOperationRequest): Promise<FinancialOperationDto>
  cancelOperation(accessToken: string, operationId: string, request: CancelFinanceEntryRequest): Promise<FinancialOperationDto>
  restoreOperation(accessToken: string, operationId: string): Promise<FinancialOperationDto>
  createAccrual(accessToken: string, request: CreateAccrualRequest): Promise<AccrualDto>
  createIrregularAccrual(accessToken: string, request: CreateIrregularAccrualRequest): Promise<AccrualDto>
  createDebtTransfer(accessToken: string, request: CreateDebtTransferRequest): Promise<AccrualDto>
  updateAccrual(accessToken: string, accrualId: string, request: CreateAccrualRequest): Promise<AccrualDto>
  cancelAccrual(accessToken: string, accrualId: string, request: CancelFinanceEntryRequest): Promise<AccrualDto>
  restoreAccrual(accessToken: string, accrualId: string): Promise<AccrualDto>
  createSupplierAccrual(accessToken: string, request: CreateSupplierAccrualRequest): Promise<SupplierAccrualDto>
  updateSupplierAccrual(accessToken: string, supplierAccrualId: string, request: CreateSupplierAccrualRequest): Promise<SupplierAccrualDto>
  cancelSupplierAccrual(accessToken: string, supplierAccrualId: string, request: CancelFinanceEntryRequest): Promise<SupplierAccrualDto>
  restoreSupplierAccrual(accessToken: string, supplierAccrualId: string): Promise<SupplierAccrualDto>
  generateRegularAccruals(accessToken: string, request: GenerateRegularAccrualsRequest): Promise<RegularAccrualGenerationResultDto>
  generateRegularCatalogAccruals(accessToken: string, request: GenerateRegularCatalogAccrualsRequest): Promise<RegularCatalogAccrualGenerationResultDto>
  previewRegularAccrualRecalculation?(accessToken: string, request: { incomeTypeId: string; tariffId: string; accountingMonth: string }, signal?: AbortSignal): Promise<RegularAccrualRecalculationPreviewDto>
  applyRegularAccrualRecalculation?(accessToken: string, request: { incomeTypeId: string; tariffId: string; accountingMonth: string; expectedPreviewFingerprint: string; reason?: string }): Promise<RegularAccrualRecalculationPreviewDto>
  generateSupplierGroupSalaryAccruals(accessToken: string, request: GenerateSupplierGroupSalaryAccrualsRequest): Promise<SupplierGroupSalaryAccrualGenerationResultDto>
  generateFeeCampaignAccruals(accessToken: string, request: GenerateFeeCampaignAccrualsRequest): Promise<FeeCampaignAccrualGenerationResultDto>
  createMeterReading(accessToken: string, request: CreateMeterReadingRequest): Promise<MeterReadingDto>
  savePaymentFormMeterReading?(accessToken: string, request: SavePaymentFormMeterReadingRequest): Promise<MeterReadingDto>
  updateMeterReading(accessToken: string, meterReadingId: string, request: CreateMeterReadingRequest): Promise<MeterReadingDto>
  correctHistoricalMeterReading?(accessToken: string, meterReadingId: string, request: CorrectHistoricalMeterReadingRequest): Promise<MeterReadingDto>
  cancelMeterReading(accessToken: string, meterReadingId: string, request: CancelFinanceEntryRequest): Promise<MeterReadingDto>
  restoreMeterReading(accessToken: string, meterReadingId: string): Promise<MeterReadingDto>
  replaceMeterDevice?(accessToken: string, request: ReplaceMeterDeviceRequest): Promise<MeterDeviceReplacementDto>
  getMeterDevices?(accessToken: string, garageId: string, meterKind: string, signal?: AbortSignal): Promise<MeterDeviceDto[]>
  getMeterDeviceHistory?(accessToken: string, garageId: string, query: { meterKind?: string; offset: number; limit: number }, signal?: AbortSignal): Promise<FinancePagedResult<MeterDeviceDto>>
  getMeterDeviceReplacement?(accessToken: string, deviceId: string, signal?: AbortSignal): Promise<MeterDeviceReplacementDetailsDto>
  updateMeterDeviceReplacement?(accessToken: string, deviceId: string, request: UpdateMeterDeviceReplacementRequest): Promise<MeterDeviceReplacementDetailsDto>
  cancelMeterDeviceReplacement?(accessToken: string, deviceId: string, request: CancelMeterDeviceReplacementRequest): Promise<MeterDeviceReplacementCancellationDto>
}

const defaultFinanceListLimit = 50

function withLimit(path: string, limit = defaultFinanceListLimit): string {
  return `${path}?limit=${encodeURIComponent(limit)}`
}

function withQuery(path: string, params: Record<string, string | number | undefined>): string {
  const searchParams = new URLSearchParams()
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== '') {
      searchParams.set(key, String(value))
    }
  })
  const query = searchParams.toString()
  return query ? `${path}?${query}` : path
}

function toMonthStart(value?: string): string | undefined {
  return value ? `${value.slice(0, 7)}-01` : undefined
}

function toMonthEnd(value?: string): string | undefined {
  if (!value) {
    return undefined
  }
  const [year, month] = value.slice(0, 7).split('-').map(Number)
  const day = new Date(year, month, 0).getDate()
  return `${value.slice(0, 7)}-${String(day).padStart(2, '0')}`
}

async function requestJson<TResponse>(accessToken: string, path: string, init?: RequestInit): Promise<TResponse> {
  const response = await authenticatedJsonApiFetch(accessToken, path, init)

  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new FinanceApiError(
      problem?.code ?? 'finance_request_failed',
      problem?.detail ?? 'Не удалось выполнить финансовую операцию.',
      response.status,
    )
  }

  return response.json()
}

export { requestJson as requestFinanceJson }

export const financeApi: FinanceClient = {
  connectMeterServicesBatch(accessToken, request) {
    return requestJson(accessToken, '/api/finance/meter-connections/batch', { method: 'POST', body: JSON.stringify(request) })
  },
  setMeterStartValue(accessToken, request) {
    return requestJson(accessToken, '/api/finance/meter-connections/start-value', { method: 'PUT', body: JSON.stringify(request) })
  },
  previewMeterConnections(accessToken, request, signal) {
    return requestJson(accessToken, '/api/finance/meter-connections/preview', { method: 'POST', body: JSON.stringify(request), signal })
  },
  getFinancialJournalPage(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/journal/page', {
      dateFrom: params.dateFrom,
      dateTo: params.dateTo,
      entityType: params.entityType,
      counterparty: params.counterparty,
      status: params.status,
      document: params.document,
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getOperations(accessToken, limit, signal) {
    return requestJson(accessToken, withLimit('/api/finance/operations', limit), { signal })
  },
  getOperationsPage(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/operations/page', {
      dateFrom: toMonthStart(params.monthFrom),
      dateTo: toMonthEnd(params.monthTo),
      operationKind: params.operationKind,
      search: params.search,
      garageId: params.garageId,
      supplierId: params.supplierId,
      staffMemberId: params.staffMemberId,
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getAccruals(accessToken, limit, signal) {
    return requestJson(accessToken, withLimit('/api/finance/accruals', limit), { signal })
  },
  getAccrualsPage(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/accruals/page', {
      accrualId: params.accrualId,
      garageId: params.garageId,
      incomeTypeId: params.incomeTypeId,
      irregularPaymentId: params.irregularPaymentId,
      feeCampaignId: params.feeCampaignId,
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
      search: params.search,
      offset: params.offset,
      limit: params.limit,
      includeCanceled: params.includeCanceled ? 'true' : undefined,
    }), { signal })
  },
  getAccrualDueDateReviewPage(accessToken, params = {}) {
    return requestJson(accessToken, withQuery('/api/finance/accruals/due-date-review', {
      offset: params.offset,
      limit: params.limit,
    }))
  },
  getSupplierAccruals(accessToken, limit, signal) {
    return requestJson(accessToken, withLimit('/api/finance/supplier-accruals', limit), { signal })
  },
  getSupplierAccrualsPage(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/supplier-accruals/page', {
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
      search: params.search,
      supplierId: params.supplierId,
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getMeterReadings(accessToken, limit, signal) {
    return requestJson(accessToken, withLimit('/api/finance/meter-readings', limit), { signal })
  },
  getMeterReadingsPage(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/meter-readings/page', {
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
      meterKind: params.meterKind,
      search: params.search,
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getMeterReadingYearPage(accessToken, params, signal) {
    return requestJson(accessToken, withQuery('/api/finance/meter-readings/year', {
      year: params.year,
      meterKind: params.meterKind,
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getMissingMeterReadings(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/meter-readings/missing', {
      accountingMonth: toMonthStart(params.accountingMonth),
      meterKind: params.meterKind,
      search: params.search,
      limit: params.limit,
    }), { signal })
  },
  getGarageBalanceHistory(accessToken, garageId, params = {}, signal) {
    return requestJson(accessToken, withQuery(`/api/finance/garages/${garageId}/balance-history`, {
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
    }), { signal })
  },
  getGarageOverdueDebt(accessToken, garageId, signal) {
    return requestJson(accessToken, `/api/finance/garages/${garageId}/overdue-debt`, { signal })
  },
  getGarageFullPaymentQuote(accessToken, garageId, signal) {
    return requestJson(accessToken, `/api/finance/garages/${garageId}/full-payment-quote`, { signal })
  },
  getGarageIncomeWorksheet(accessToken, garageId, params = {}, signal) {
    return requestJson(accessToken, withQuery(`/api/finance/garages/${garageId}/income-worksheet`, {
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
      refreshOnly: params.refreshOnly?.toString(),
    }), { signal })
  },
  getGarageAnnualPayments(accessToken, garageId, year, signal) {
    return requestJson(accessToken, withQuery(`/api/finance/garages/${garageId}/annual-payments`, { year }), { signal })
  },
  calculateGarageAnnualPayments(accessToken, garageId, year, signal) {
    return requestJson(accessToken, withQuery(`/api/finance/garages/${garageId}/annual-payments/calculate`, { year }), {
      method: 'POST',
      signal,
    })
  },
  previewGarageAnnualPayments(accessToken, request, signal) {
    return requestJson(accessToken, withQuery('/api/finance/garage-annual-payments/preview', {
      peopleCount: request.peopleCount,
      floorCount: request.floorCount,
      initialWaterMeterValue: request.initialWaterMeterValue ?? undefined,
      initialElectricityMeterValue: request.initialElectricityMeterValue ?? undefined,
    }), {
      signal,
    })
  },
  getExpenseWorksheet(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/expenses-worksheet', {
      accountingMonth: toMonthStart(params.accountingMonth),
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
    }), { signal })
  },
  getSummary(accessToken, params = {}, signal) {
    return requestJson(accessToken, withQuery('/api/finance/summary', {
      dateFrom: toMonthStart(params.monthFrom),
      dateTo: toMonthEnd(params.monthTo),
      search: params.search,
    }), { signal })
  },
  getExpenseWorksheetSupplierBreakdown(accessToken, params, signal) {
    return requestJson(accessToken, withQuery('/api/finance/expenses-worksheet/supplier-breakdown', {
      supplierId: params.supplierId,
      expenseTypeId: params.expenseTypeId,
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getExpenseWorksheetStaffBreakdown(accessToken, params, signal) {
    return requestJson(accessToken, withQuery('/api/finance/expenses-worksheet/staff-breakdown', {
      staffMemberId: params.staffMemberId,
      expenseTypeId: params.expenseTypeId,
      monthFrom: toMonthStart(params.monthFrom),
      monthTo: toMonthStart(params.monthTo),
      offset: params.offset,
      limit: params.limit,
    }), { signal })
  },
  getSupplierOpeningBalance(accessToken, supplierId, monthFrom, signal) {
    return requestJson(accessToken, withQuery(`/api/finance/suppliers/${supplierId}/opening-balance`, {
      monthFrom: toMonthStart(monthFrom),
    }), { signal })
  },
  calculateGarageIncomeWorksheet(accessToken, garageId, request, signal) {
    return requestJson(accessToken, `/api/finance/garages/${garageId}/income-worksheet/calculate`, {
      method: 'POST',
      body: JSON.stringify({
        monthFrom: toMonthStart(request.monthFrom),
        monthTo: toMonthStart(request.monthTo),
      }),
      signal,
    })
  },
  getFinancialReportPeriod(accessToken, params, signal) {
    return requestJson(accessToken, withQuery('/api/finance/financial-report-period', params), { signal })
  },
  getIncomePaymentWarning(accessToken, request, signal) {
    return requestJson(accessToken, '/api/finance/income/payment-warning', { method: 'POST', body: JSON.stringify(request), signal })
  },
  createIncome(accessToken, request) {
    return requestJson(accessToken, '/api/finance/income', { method: 'POST', body: JSON.stringify(request) })
  },
  createFullGaragePayment(accessToken, request) {
    return requestJson(accessToken, '/api/finance/income/full-payment', { method: 'POST', body: JSON.stringify(request) })
  },
  updateIncome(accessToken, operationId, request) {
    return requestJson(accessToken, `/api/finance/operations/${operationId}/income`, { method: 'PUT', body: JSON.stringify(request) })
  },
  createExpense(accessToken, request) {
    return requestJson(accessToken, '/api/finance/expense', { method: 'POST', body: JSON.stringify(request) })
  },
  updateStaffSalaryAccrual(accessToken, staffMemberId, request) {
    return requestJson(accessToken, `/api/finance/staff-salary-accruals/${staffMemberId}`, { method: 'PUT', body: JSON.stringify(request) })
  },
  createStaffPayment(accessToken, request) {
    return requestJson(accessToken, '/api/finance/staff-payments', { method: 'POST', body: JSON.stringify(request) })
  },
  updateStaffPayment(accessToken, operationId, request) {
    return requestJson(accessToken, `/api/finance/staff-payments/${operationId}`, { method: 'PUT', body: JSON.stringify(request) })
  },
  createStaffSalaryAdjustment(accessToken, request) {
    return requestJson(accessToken, '/api/finance/staff-salary-adjustments', { method: 'POST', body: JSON.stringify(request) })
  },
  updateStaffSalaryAdjustment(accessToken, adjustmentId, request) {
    return requestJson(accessToken, `/api/finance/staff-salary-adjustments/${adjustmentId}`, { method: 'PUT', body: JSON.stringify(request) })
  },
  cancelStaffSalaryAdjustment(accessToken, adjustmentId, request) {
    return requestJson(accessToken, `/api/finance/staff-salary-adjustments/${adjustmentId}/cancel`, { method: 'POST', body: JSON.stringify(request) })
  },
  restoreStaffSalaryAdjustment(accessToken, adjustmentId, expectedVersion) {
    return requestJson(accessToken, `/api/finance/staff-salary-adjustments/${adjustmentId}/restore`, { method: 'POST', body: JSON.stringify({ expectedVersion }) })
  },
  createCashBankTransfer(accessToken, request) {
    return requestJson(accessToken, '/api/finance/cash-bank-transfers', { method: 'POST', body: JSON.stringify(request) })
  },
  updateExpense(accessToken, operationId, request) {
    return requestJson(accessToken, `/api/finance/operations/${operationId}/expense`, { method: 'PUT', body: JSON.stringify(request) })
  },
  cancelOperation(accessToken, operationId, request) {
    return requestJson(accessToken, `/api/finance/operations/${operationId}/cancel`, { method: 'POST', body: JSON.stringify(request) })
  },
  restoreOperation(accessToken, operationId) {
    return requestJson(accessToken, `/api/finance/operations/${operationId}/restore`, { method: 'POST' })
  },
  createAccrual(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals', { method: 'POST', body: JSON.stringify(request) })
  },
  createIrregularAccrual(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals/irregular', { method: 'POST', body: JSON.stringify(request) })
  },
  createDebtTransfer(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals/debt-transfer', { method: 'POST', body: JSON.stringify(request) })
  },
  updateAccrual(accessToken, accrualId, request) {
    return requestJson(accessToken, `/api/finance/accruals/${accrualId}`, { method: 'PUT', body: JSON.stringify(request) })
  },
  cancelAccrual(accessToken, accrualId, request) {
    return requestJson(accessToken, `/api/finance/accruals/${accrualId}/cancel`, { method: 'POST', body: JSON.stringify(request) })
  },
  restoreAccrual(accessToken, accrualId) {
    return requestJson(accessToken, `/api/finance/accruals/${accrualId}/restore`, { method: 'POST' })
  },
  createSupplierAccrual(accessToken, request) {
    return requestJson(accessToken, '/api/finance/supplier-accruals', { method: 'POST', body: JSON.stringify(request) })
  },
  updateSupplierAccrual(accessToken, supplierAccrualId, request) {
    return requestJson(accessToken, `/api/finance/supplier-accruals/${supplierAccrualId}`, { method: 'PUT', body: JSON.stringify(request) })
  },
  cancelSupplierAccrual(accessToken, supplierAccrualId, request) {
    return requestJson(accessToken, `/api/finance/supplier-accruals/${supplierAccrualId}/cancel`, { method: 'POST', body: JSON.stringify(request) })
  },
  restoreSupplierAccrual(accessToken, supplierAccrualId) {
    return requestJson(accessToken, `/api/finance/supplier-accruals/${supplierAccrualId}/restore`, { method: 'POST' })
  },
  generateRegularAccruals(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals/generate-regular', { method: 'POST', body: JSON.stringify(request) })
  },
  generateRegularCatalogAccruals(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals/generate-regular-catalog', { method: 'POST', body: JSON.stringify(request) })
  },
  previewRegularAccrualRecalculation(accessToken, request, signal) {
    return requestJson(accessToken, '/api/finance/accruals/recalculation-preview', {
      method: 'POST',
      body: JSON.stringify({ ...request, accountingMonth: toMonthStart(request.accountingMonth) }),
      signal,
    })
  },
  applyRegularAccrualRecalculation(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals/recalculate-unpaid', {
      method: 'POST',
      body: JSON.stringify({ ...request, accountingMonth: toMonthStart(request.accountingMonth) }),
    })
  },
  generateSupplierGroupSalaryAccruals(accessToken, request) {
    return requestJson(accessToken, '/api/finance/supplier-accruals/generate-salary', { method: 'POST', body: JSON.stringify(request) })
  },
  generateFeeCampaignAccruals(accessToken, request) {
    return requestJson(accessToken, '/api/finance/accruals/generate-fee-campaign', { method: 'POST', body: JSON.stringify(request) })
  },
  createMeterReading(accessToken, request) {
    return requestJson(accessToken, '/api/finance/meter-readings', { method: 'POST', body: JSON.stringify(request) })
  },
  savePaymentFormMeterReading(accessToken, request) {
    return requestJson(accessToken, '/api/finance/payment-form/meter-reading', { method: 'PUT', body: JSON.stringify(request) })
  },
  updateMeterReading(accessToken, meterReadingId, request) {
    return requestJson(accessToken, `/api/finance/meter-readings/${meterReadingId}`, { method: 'PUT', body: JSON.stringify(request) })
  },
  correctHistoricalMeterReading(accessToken, meterReadingId, request) {
    return requestJson(accessToken, `/api/finance/meter-readings/${meterReadingId}/historical-correction`, { method: 'PUT', body: JSON.stringify(request) })
  },
  cancelMeterReading(accessToken, meterReadingId, request) {
    return requestJson(accessToken, `/api/finance/meter-readings/${meterReadingId}/cancel`, { method: 'POST', body: JSON.stringify(request) })
  },
  restoreMeterReading(accessToken, meterReadingId) {
    return requestJson(accessToken, `/api/finance/meter-readings/${meterReadingId}/restore`, { method: 'POST' })
  },
  replaceMeterDevice(accessToken, request) {
    return requestJson(accessToken, '/api/finance/meter-devices/replace', { method: 'POST', body: JSON.stringify(request) })
  },
  getMeterDevices(accessToken, garageId, meterKind, signal) {
    return requestJson(accessToken, withQuery('/api/finance/meter-devices', { garageId, meterKind }), { signal })
  },
  getMeterDeviceHistory(accessToken, garageId, query, signal) {
    return requestJson(accessToken, withQuery('/api/finance/meter-devices/history', { garageId, ...query }), { signal })
  },
  getMeterDeviceReplacement(accessToken, deviceId, signal) {
    return requestJson(accessToken, `/api/finance/meter-devices/${encodeURIComponent(deviceId)}/replacement`, { signal })
  },
  updateMeterDeviceReplacement(accessToken, deviceId, request) {
    return requestJson(accessToken, `/api/finance/meter-devices/${encodeURIComponent(deviceId)}/replacement`, { method: 'PUT', body: JSON.stringify(request) })
  },
  cancelMeterDeviceReplacement(accessToken, deviceId, request) {
    return requestJson(accessToken, `/api/finance/meter-devices/${encodeURIComponent(deviceId)}/cancel-replacement`, { method: 'POST', body: JSON.stringify(request) })
  },
}
