namespace ProjectD // 프로젝트 공통 네임스페이스
{
    public static class Words // 언어별 공통 화면 문구
    {
        public static string Back => PanelUI.L("뒤로", "Back"); // 뒤로 가기 문구
        public static string Cancel => PanelUI.L("취소", "Cancel"); // 취소 문구
        public static string Continue => PanelUI.L("이어하기", "Continue"); // 이어하기 문구
        public static string NewGame => PanelUI.L("새 게임", "New game"); // 새 게임 문구
        public static string Lobby => PanelUI.L("로비로 복귀", "Return to lobby"); // 로비 복귀 문구
        public static string Deploy => PanelUI.L("작전 개시", "Deploy"); // 작전 개시 문구
        public static string Start => PanelUI.L("웨이브 시작", "Start wave"); // 웨이브 개시 문구
        public static string Retry => PanelUI.L("재도전", "Retry"); // 재도전 문구
        public static string Sector => PanelUI.L("외곽 방어선", "Outer perimeter"); // 외곽 방어선 명칭
    }
}
