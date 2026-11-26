# AI Trend & Daily Briefing - Module Architecture & Rules

이 문서는 GateHelper의 AI Trend & Daily Briefing 모듈 아키텍처 규칙입니다.

## 📌 개요
- **성격**: 글로벌 GitHub Trending 및 테크 뉴스 실시간 수집 + Gemini AI 한국어 분석/요약 브리핑 시스템
- **진입점**: `MainUI` 3번 탭 (`btnAiTrend`) ➔ `AiTrendForm` (단독 MaterialForm)
- **핵심 컴포넌트**:
  - `AiTrendForm.cs`: 단독 MaterialSkin 창
  - `AiTrendControl.cs`: 메인 뷰어 컨트롤
  - `AiTrendService.cs`: 네트워크 수집, Gemini 2.5 Flash API 연동, 백그라운드 프리로딩 인터락
  - `GeminiApiKeyForm.cs`: 개인 발급 API Key 설정 및 영구 저장 폼

## 🛡️ 성능 및 제로 리소스 수칙
1. **백그라운드 프리로딩 인터락 (`IsUiActive`)**:
   - UI에서 사용자가 카테고리를 조회 중이거나 메인 작업(`Util.IsAnyMainOperationBusy()`) 진행 시 백그라운드 프리로딩 양보
2. **네트워크 오류 안전망**:
   - API Key 미설정 또는 사내망 방화벽 차단 시 내장 오프라인 스타터팩으로 즉시 무중단 폴백
3. **API Key 보안**:
   - `Util_Option.SaveUserOptions`를 통해 로컬 `_meta`에 안전하게 영구 저장
