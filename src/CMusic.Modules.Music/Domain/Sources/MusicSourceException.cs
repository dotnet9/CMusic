namespace CMusic.Modules.Music.Domain.Sources;

/// <summary>音源检索 / 解析抛出的用户可读错误(状态行直显):适配器抛它,用例按源计成败。
/// 可派生(如 GD 的「曲库源上游下架」)细化语义,用例仍按基类捕获。</summary>
public class MusicSourceException(string message) : Exception(message);
