using UdonLint.Pipeline;

namespace UdonLint.Rules;

public static class RuleDescriptors
{
    public static readonly RuleDescriptor ContinuousUnsupportedType = new(
        "C001", "continuous_synced_array_or_string", DiagnosticSeverity.Error, FixConfidence.Certain,
        "Continuous 동기화 모드에서는 [UdonSynced] 배열과 string을 직렬화할 수 없습니다. 이 진단은 속성과 필드 형식만 비교하는 syntax-only 확정 판정입니다.",
        "클래스의 UdonBehaviourSyncMode를 Manual로 바꾸고, 값이 변경된 직후 RequestSerialization()을 호출하세요.");

    public static readonly RuleDescriptor DisabledModeWithSyncedField = new(
        "C001", "disabled_mode_with_synced_field", DiagnosticSeverity.Error, FixConfidence.Certain,
        "None 또는 NoVariableSync 동기화 모드와 [UdonSynced] 필드가 동시에 선언되어 있어 필드 동기화가 불가능합니다.",
        "동기화가 필요하면 UdonBehaviourSyncMode를 Manual 또는 Continuous로 바꾸고, 필요하지 않으면 [UdonSynced]를 제거하세요.");

    public static readonly RuleDescriptor ContinuousSerializationRequest = new(
        "C001", "continuous_request_serialization", DiagnosticSeverity.Error, FixConfidence.Certain,
        "Continuous 모드에서 RequestSerialization()을 호출해도 수동 직렬화 요청은 의미가 없습니다. Manual 모드를 의도했을 가능성이 큽니다.",
        "명시적 전송 시점을 원하면 UdonBehaviourSyncMode를 Manual로 바꾸고 호출을 유지하세요. 연속 동기화가 맞다면 RequestSerialization() 호출을 제거하세요.");

    public static readonly RuleDescriptor ImplicitSyncMode = new(
        "C001", "implicit_sync_mode_with_synced_field", DiagnosticSeverity.Warning, FixConfidence.Suggestion,
        "[UdonSynced] 필드가 있지만 UdonBehaviourSyncMode가 없습니다. 기본 Any는 인스턴스별 인스펙터 설정에 따라 실제 모드가 달라져 코드만으로 동작을 보장할 수 없습니다.",
        "클래스에 [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)] 또는 의도에 맞는 명시적 모드를 추가하고 인스펙터 의존성을 제거하세요.");

    public static readonly RuleDescriptor SparseContinuousUpdates = new(
        "C001", "continuous_sparse_updates", DiagnosticSeverity.Info, FixConfidence.Suggestion,
        "Continuous 모드의 synced 필드가 Update 계열이나 반복문이 아닌 이벤트성 코드에서만 변경됩니다. 파일 내 대입 위치를 이름으로 추적한 syntax-only 휴리스틱입니다.",
        "값이 드물게 바뀌는 상태라면 Manual 모드로 전환하고 실제 변경 직후 RequestSerialization()을 한 번 호출해 대역폭을 줄이세요.");

    public static readonly RuleDescriptor UpdateLookup = new(
        "P001", "update_expensive_lookup", DiagnosticSeverity.Warning, FixConfidence.Suggestion,
        "Update/LateUpdate/FixedUpdate 안에서 GetComponent, Find 또는 GetPlayerById 이름의 호출을 발견했습니다. 의미 분석 없이 호출 이름으로 판정하는 휴리스틱이므로 실제 API인지 확인이 필요합니다.",
        "초기화 시점(Start 등)에 참조를 한 번 조회해 필드에 캐시하고, 프레임 콜백에서는 캐시된 참조를 사용하세요.");

    public static readonly RuleDescriptor MissingSuppressionReason = new(
        "M001", "missing_suppression_reason", DiagnosticSeverity.Warning, FixConfidence.Suggestion,
        "disable-next-line 억제에 '-- 사유'가 없습니다. 억제는 적용되지만 검토자가 예외의 근거를 판단할 수 없습니다.",
        "억제 주석 끝에 '-- 이 예외가 안전한 구체적 이유'를 추가하거나, 원인을 수정한 뒤 억제를 제거하세요.");

    public static RuleDescriptor UnknownSuppressionRule(IEnumerable<string> unknownIds) => new(
        "M002", "unknown_suppression_rule", DiagnosticSeverity.Warning, FixConfidence.Certain,
        $"억제 주석에 알 수 없는 규칙 ID({string.Join(", ", unknownIds)})가 있어 이 억제 전체를 적용하지 않았습니다.",
        $"규칙 ID의 철자를 {RuleRegistry.KnownIdList} 중 하나로 고치거나 불필요한 ID를 제거하세요.");

    public static readonly RuleDescriptor SuppressionWithoutTarget = new(
        "M002", "suppression_without_target", DiagnosticSeverity.Warning, FixConfidence.Certain,
        "disable-next-line 아래에 억제할 수 있는 구문(문장 또는 필드 선언)이 없어 이 억제가 아무 효과도 내지 않습니다. 클래스나 메서드 선언 전체는 억제 대상이 될 수 없습니다.",
        "억제 주석을 대상 문장 또는 필드 선언 바로 위로 옮기거나, 필요 없다면 제거하세요.");
}
