namespace ProjectD // 게임 공통 번역을 모은다.
{
    public static class Words // 반복되는 문구를 동일한 키로 조회한다.
    {
        public static string Back => PanelUI.L("뒤로", "Back"); // 이전 화면 이동을 표시한다.
        public static string Cancel => PanelUI.L("취소", "Cancel"); // 팝업의 취소 문구를 표시한다.
        public static string Continue => PanelUI.L("이어하기", "Continue"); // 진행 복귀를 표시한다.
        public static string NewGame => PanelUI.L("새 게임", "New game"); // 새 게임 버튼에 쓴다.
        public static string Lobby => PanelUI.L("로비로 복귀", "Return to lobby"); // 작전 종료 후 복귀를 표시한다.
        public static string Deploy => PanelUI.L("작전 개시", "Deploy"); // 출격 확정 버튼에 쓴다.
        public static string Start => PanelUI.L("웨이브 시작", "Start wave"); // 조기 시작 요청에 쓴다.
        public static string Retry => PanelUI.L("재도전", "Retry"); // 결과 화면에서 다시 도전한다.
        public static string Sector => PanelUI.L("외곽 방어선", "Outer perimeter"); // 훈련 전장의 이름을 일관되게 표시한다.
    }
}
