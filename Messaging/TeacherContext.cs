namespace MasterOfSkips.Messaging;

// Доступен только преподавателю на внутреннем порту сервиса истории.
public sealed record TeacherContext(TeacherRuleData Rule, Subject[] AskedYesterday);
