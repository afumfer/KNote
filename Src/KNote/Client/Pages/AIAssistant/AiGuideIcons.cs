namespace KNote.Client.Pages.AIAssistant;

// The icon (Material Symbols) of each group of the guide of the assistant (AiAssistantGuideGroupDto.Id).
public static class AiGuideIcons
{
    public static string Of(string? groupId) => groupId switch
    {
        "find" => "search",
        "write" => "edit_note",
        "tasks" => "task_alt",
        "documents" => "description",
        "knowledge" => "menu_book",
        "hygiene" => "cleaning_services",
        "internet" => "public",
        _ => "smart_toy"
    };
}
